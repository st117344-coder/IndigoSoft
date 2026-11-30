using MarketPulse.Domain.Models;
using MarketPulse.Infrastructure.Deduplication;
using NUnit.Framework;
using Assert = NUnit.Framework.Legacy.ClassicAssert;

namespace MarketPulse.Tests;

public class DupeGuardTests
{
    [Test]
    public void Same_tick_is_rejected_inside_window()
    {
        var guard = new RecentPrintGuard(TimeSpan.FromSeconds(30));
        var print = new PricePrint("birzha1", "AAA", 100m, 1m, DateTimeOffset.UtcNow);

        Assert.IsTrue(guard.Admit(print));
        Assert.IsFalse(guard.Admit(print));
    }

    [Test]
    public void Different_fields_are_accepted()
    {
        var guard = new RecentPrintGuard(TimeSpan.FromSeconds(30));
        var ts = DateTimeOffset.UtcNow;

        Assert.IsTrue(guard.Admit(new PricePrint("birzha1", "AAA", 100m, 1m, ts)));
        Assert.IsTrue(guard.Admit(new PricePrint("birzha1", "AAA", 101m, 1m, ts)));
        Assert.IsTrue(guard.Admit(new PricePrint("birzha2", "AAA", 100m, 1m, ts)));
    }

    [Test]
    public async Task Concurrent_same_tick_only_one_passes()
    {
        var guard = new RecentPrintGuard(TimeSpan.FromMinutes(1));
        var print = new PricePrint("birzha1", "BBB", 2000m, 0.5m, DateTimeOffset.UtcNow);
        var admitted = 0;

        var tasks = Enumerable.Range(0, 32).Select(_ => Task.Run(() =>
        {
            if (guard.Admit(print))
                Interlocked.Increment(ref admitted);
        })).ToArray();

        await Task.WhenAll(tasks);
        Assert.AreEqual(1, admitted);
    }

    [Test]
    public async Task Concurrent_different_ticks_all_pass()
    {
        var guard = new RecentPrintGuard(TimeSpan.FromMinutes(1));
        var baseTs = DateTimeOffset.UtcNow;
        const int n = 5000;
        var admitted = 0;

        var tasks = Enumerable.Range(0, n).Select(i => Task.Run(() =>
        {
            var print = new PricePrint("birzha1", "AAA", 100m + i, 1m, baseTs.AddMilliseconds(i));
            if (guard.Admit(print))
                Interlocked.Increment(ref admitted);
        })).ToArray();

        await Task.WhenAll(tasks);
        Assert.AreEqual(n, admitted);
    }
}
