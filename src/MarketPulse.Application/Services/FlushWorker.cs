using System.Threading.Channels;
using MarketPulse.Application.Stats;
using MarketPulse.Domain.Abstractions;
using MarketPulse.Domain.Models;
using MarketPulse.Domain.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MarketPulse.Application.Services;

public sealed class FlushWorker
{
    private readonly IQuoteSink sink;
    private readonly PulseSettings settings;
    private readonly PulseCounters counters;
    private readonly ILogger<FlushWorker> log;
    private readonly Channel<PricePrint> queue;
    private readonly List<PricePrint> holdBox = [];
    private readonly object holdGate = new();

    public FlushWorker(
        IQuoteSink sink,
        IOptions<PulseSettings> settings,
        PulseCounters counters,
        ILogger<FlushWorker> log)
    {
        this.sink = sink;
        this.settings = settings.Value;
        this.counters = counters;
        this.log = log;

        queue = Channel.CreateBounded<PricePrint>(new BoundedChannelOptions(this.settings.queueCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        });
    }

    public ChannelWriter<PricePrint> Inbox => queue.Writer;
    public int RoughDepth => queue.Reader.Count;

    public async Task RunAsync(CancellationToken ct)
    {
        var batch = new List<PricePrint>(settings.flushSize);
        var flushEvery = TimeSpan.FromMilliseconds(settings.flushEveryMs);

        try
        {
            while (!ct.IsCancellationRequested)
            {
                while (batch.Count < settings.flushSize && queue.Reader.TryRead(out var print))
                    batch.Add(print);

                counters.SetQueueDepth(queue.Reader.Count);

                if (batch.Count >= settings.flushSize)
                {
                    await PushAsync(batch, ct);
                    continue;
                }

                using var slice = CancellationTokenSource.CreateLinkedTokenSource(ct);
                slice.CancelAfter(flushEvery);

                try
                {
                    while (batch.Count < settings.flushSize &&
                           await queue.Reader.WaitToReadAsync(slice.Token))
                    {
                        while (batch.Count < settings.flushSize && queue.Reader.TryRead(out var print))
                            batch.Add(print);

                        if (batch.Count >= settings.flushSize)
                            break;
                    }
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                }

                if (batch.Count > 0)
                    await PushAsync(batch, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }

        if (batch.Count > 0)
        {
            try
            {
                await PushAsync(batch, CancellationToken.None);
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "flush leftover failed");
                ParkOrToss(batch.ToArray());
                batch.Clear();
            }
        }
    }

    public async Task SealAndDrainAsync(CancellationToken ct)
    {
        queue.Writer.TryComplete();
        var batch = new List<PricePrint>(settings.flushSize);

        while (await queue.Reader.WaitToReadAsync(ct))
        {
            while (queue.Reader.TryRead(out var print))
            {
                batch.Add(print);
                if (batch.Count >= settings.flushSize)
                    await PushAsync(batch, ct);
            }
        }

        if (batch.Count > 0)
            await PushAsync(batch, ct);

        await FlushHoldAsync(ct);
    }

    private async Task PushAsync(List<PricePrint> batch, CancellationToken ct)
    {
        if (batch.Count == 0)
            return;

        var payload = batch.ToArray();
        batch.Clear();

        if (await SaveWithRetryAsync(payload, ct))
            await FlushHoldAsync(ct);

        counters.SetHeld(CountHeld());
        counters.SetQueueDepth(queue.Reader.Count);
    }

    private async Task FlushHoldAsync(CancellationToken ct)
    {
        PricePrint[] leftover;
        lock (holdGate)
        {
            if (holdBox.Count == 0)
                return;

            leftover = holdBox.ToArray();
            holdBox.Clear();
        }

        log.LogInformation("replaying hold buffer, n={Count}", leftover.Length);
        await SaveWithRetryAsync(leftover, ct);
        counters.SetHeld(CountHeld());
    }

    private async Task<bool> SaveWithRetryAsync(PricePrint[] payload, CancellationToken ct)
    {
        var delay = settings.pgBackoffMs;

        for (var attempt = 1; attempt <= settings.pgAttempts; attempt++)
        {
            try
            {
                await sink.SaveManyAsync(payload, ct);
                counters.MarkSaved(payload.Length);
                return true;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                ParkOrToss(payload);
                throw;
            }
            catch (Exception ex)
            {
                counters.MarkPgFail();
                log.LogWarning(ex, "db write failed {Attempt}/{Max}, size={Count}",
                    attempt, settings.pgAttempts, payload.Length);

                if (attempt == settings.pgAttempts)
                {
                    ParkOrToss(payload);
                    return false;
                }

                try
                {
                    await Task.Delay(delay, ct);
                }
                catch (OperationCanceledException)
                {
                    ParkOrToss(payload);
                    throw;
                }

                delay = Math.Min(delay * 2, 5000);
            }
        }

        return false;
    }

    private void ParkOrToss(PricePrint[] payload)
    {
        lock (holdGate)
        {
            var room = settings.holdLimit - holdBox.Count;
            if (room <= 0)
            {
                counters.MarkTossed(payload.Length);
                log.LogError("hold buffer full ({Limit}), dropped {Count}", settings.holdLimit, payload.Length);
                return;
            }

            var take = Math.Min(room, payload.Length);
            holdBox.AddRange(payload.Take(take));

            if (take < payload.Length)
            {
                var lost = payload.Length - take;
                counters.MarkTossed(lost);
                log.LogError("hold overflow, kept {Parked}, dropped {Lost}", take, lost);
            }
            else
            {
                log.LogWarning("parked {Count} ticks in memory", take);
            }
        }

        counters.SetHeld(CountHeld());
    }

    private int CountHeld()
    {
        lock (holdGate)
            return holdBox.Count;
    }
}
