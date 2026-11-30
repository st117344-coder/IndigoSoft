using MarketPulse.Application.Services;
using MarketPulse.Application.Stats;
using MarketPulse.Domain.Abstractions;
using MarketPulse.Domain.Models;
using MarketPulse.Domain.Options;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using Assert = NUnit.Framework.Legacy.ClassicAssert;

namespace MarketPulse.Tests;

public class FlushWorkerFailureTests
{
    [Test]
    public async Task Db_down_parks_or_drops_with_counters()
    {
        var sink = new FlakySink(failTimes: 100);
        var opts = Microsoft.Extensions.Options.Options.Create(new PulseSettings
        {
            queueCapacity = 1000,
            flushSize = 10,
            flushEveryMs = 50,
            pgAttempts = 2,
            pgBackoffMs = 10,
            holdLimit = 1000,
            drainSec = 2
        });
        var counters = new PulseCounters();
        var worker = new FlushWorker(sink, opts, counters, NullLogger<FlushWorker>.Instance);

        using var cts = new CancellationTokenSource();
        var run = worker.RunAsync(cts.Token);

        for (var i = 0; i < 25; i++)
        {
            await worker.Inbox.WriteAsync(
                new PricePrint("birzha1", "AAA", 100 + i, 1m, DateTimeOffset.UtcNow.AddMilliseconds(i)),
                cts.Token);
        }

        await Task.Delay(400);
        cts.Cancel();
        await run;

        using var drainCts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await worker.SealAndDrainAsync(drainCts.Token);

        Assert.Greater(counters.PgFails, 0);
        Assert.AreEqual(0, counters.Saved);
        Assert.GreaterOrEqual(counters.Held + counters.Tossed, 25);
    }

    [Test]
    public async Task Transient_db_error_recovers()
    {
        var sink = new FlakySink(failTimes: 1);
        var opts = Microsoft.Extensions.Options.Options.Create(new PulseSettings
        {
            queueCapacity = 500,
            flushSize = 5,
            flushEveryMs = 30,
            pgAttempts = 5,
            pgBackoffMs = 20,
            holdLimit = 1000,
            drainSec = 2
        });
        var counters = new PulseCounters();
        var worker = new FlushWorker(sink, opts, counters, NullLogger<FlushWorker>.Instance);

        using var cts = new CancellationTokenSource();
        var run = worker.RunAsync(cts.Token);

        for (var i = 0; i < 5; i++)
        {
            await worker.Inbox.WriteAsync(
                new PricePrint("birzha2", "BBB", 2000 + i, 0.1m, DateTimeOffset.UtcNow.AddMilliseconds(i)),
                cts.Token);
        }

        await Task.Delay(500);
        cts.Cancel();
        await run;

        using var drainCts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await worker.SealAndDrainAsync(drainCts.Token);

        Assert.GreaterOrEqual(counters.Saved, 5);
        Assert.AreEqual(0, counters.Tossed);
    }

    [Test]
    public async Task Hold_is_flushed_after_db_recovers()
    {
        var sink = new SwitchableSink { Down = true };
        var opts = Microsoft.Extensions.Options.Options.Create(new PulseSettings
        {
            queueCapacity = 500,
            flushSize = 5,
            flushEveryMs = 30,
            pgAttempts = 2,
            pgBackoffMs = 10,
            holdLimit = 1000,
            drainSec = 2
        });
        var counters = new PulseCounters();
        var worker = new FlushWorker(sink, opts, counters, NullLogger<FlushWorker>.Instance);

        using var cts = new CancellationTokenSource();
        var run = worker.RunAsync(cts.Token);

        for (var i = 0; i < 10; i++)
        {
            await worker.Inbox.WriteAsync(
                new PricePrint("birzha1", "AAA", 100 + i, 1m, DateTimeOffset.UtcNow.AddMilliseconds(i)),
                cts.Token);
        }

        await WaitUntil(() => counters.Held > 0, TimeSpan.FromSeconds(2));
        Assert.AreEqual(0, counters.Saved);

        sink.Down = false;

        for (var i = 10; i < 15; i++)
        {
            await worker.Inbox.WriteAsync(
                new PricePrint("birzha1", "AAA", 100 + i, 1m, DateTimeOffset.UtcNow.AddMilliseconds(i)),
                cts.Token);
        }

        await WaitUntil(() => counters.Saved >= 15 && counters.Held == 0, TimeSpan.FromSeconds(3));

        cts.Cancel();
        await run;

        using var drainCts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await worker.SealAndDrainAsync(drainCts.Token);

        Assert.GreaterOrEqual(counters.Saved, 15);
        Assert.AreEqual(0, counters.Held);
        Assert.AreEqual(0, counters.Tossed);
    }

    private static async Task WaitUntil(Func<bool> cond, TimeSpan timeout)
    {
        var start = DateTime.UtcNow;
        while (DateTime.UtcNow - start < timeout)
        {
            if (cond())
                return;
            await Task.Delay(40);
        }

        throw new TimeoutException();
    }

    private sealed class FlakySink : IQuoteSink
    {
        private int failsLeft;

        public FlakySink(int failTimes) => failsLeft = failTimes;

        public Task EnsureCreatedAsync(CancellationToken ct) => Task.CompletedTask;

        public Task SaveManyAsync(IReadOnlyList<PricePrint> batch, CancellationToken ct)
        {
            if (Interlocked.Decrement(ref failsLeft) >= 0)
                throw new InvalidOperationException("db unavailable");

            return Task.CompletedTask;
        }
    }

    private sealed class SwitchableSink : IQuoteSink
    {
        public bool Down;

        public Task EnsureCreatedAsync(CancellationToken ct) => Task.CompletedTask;

        public Task SaveManyAsync(IReadOnlyList<PricePrint> batch, CancellationToken ct)
        {
            if (Down)
                throw new InvalidOperationException("db unavailable");

            return Task.CompletedTask;
        }
    }
}
