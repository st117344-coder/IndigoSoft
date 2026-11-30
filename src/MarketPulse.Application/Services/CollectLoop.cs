using MarketPulse.Application.Parsing;
using MarketPulse.Application.Stats;
using MarketPulse.Domain.Abstractions;
using MarketPulse.Domain.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MarketPulse.Application.Services;

public sealed class CollectLoop
{
    private readonly IOptions<PulseSettings> settings;
    private readonly ParserCatalog parsers;
    private readonly IDupeGuard dupeGuard;
    private readonly FlushWorker flusher;
    private readonly PulseCounters counters;
    private readonly IVenueFeedFactory feedFactory;
    private readonly ILogger<CollectLoop> log;

    public CollectLoop(
        IOptions<PulseSettings> settings,
        ParserCatalog parsers,
        IDupeGuard dupeGuard,
        FlushWorker flusher,
        PulseCounters counters,
        IVenueFeedFactory feedFactory,
        ILogger<CollectLoop> log)
    {
        this.settings = settings;
        this.parsers = parsers;
        this.dupeGuard = dupeGuard;
        this.flusher = flusher;
        this.counters = counters;
        this.feedFactory = feedFactory;
        this.log = log;
    }

    public async Task RunAsync(CancellationToken ct)
    {
        var venues = settings.Value.venues;
        if (venues.Count == 0)
            throw new InvalidOperationException("venues list is empty");

        using var ingestCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var flushTask = flusher.RunAsync(ingestCts.Token);
        var statsTask = StatsLoopAsync(ingestCts.Token);

        var feedTasks = venues.Select(link =>
        {
            var feed = feedFactory.Create(link);
            return Task.Run(
                () => feed.RunAsync((raw, token) => OnFrameAsync(feed, raw, token), ingestCts.Token),
                ingestCts.Token);
        }).ToArray();

        try
        {
            await Task.WhenAll(feedTasks);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        finally
        {
            ingestCts.Cancel();

            try { await flushTask; }
            catch (OperationCanceledException) { }

            using var drainCts = new CancellationTokenSource(TimeSpan.FromSeconds(settings.Value.drainSec));
            try
            {
                await flusher.SealAndDrainAsync(drainCts.Token);
                log.LogInformation("drain ok: {Stats}", counters.Line());
            }
            catch (Exception ex)
            {
                log.LogError(ex, "drain failed: {Stats}", counters.Line());
            }

            try { await statsTask; }
            catch (OperationCanceledException) { }
        }
    }

    private async ValueTask OnFrameAsync(IVenueFeed feed, string raw, CancellationToken ct)
    {
        counters.MarkInbound();

        var parser = parsers.ForShape(feed.Shape);
        if (!parser.TryParse(feed.VenueId, raw, out var print))
            return;

        counters.MarkParsed();

        if (!dupeGuard.Admit(print))
        {
            counters.MarkDupe();
            return;
        }

        await flusher.Inbox.WriteAsync(print, ct);
        counters.SetQueueDepth(flusher.RoughDepth);
    }

    private async Task StatsLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            log.LogInformation("{Stats}", counters.Line());
        }
    }
}
