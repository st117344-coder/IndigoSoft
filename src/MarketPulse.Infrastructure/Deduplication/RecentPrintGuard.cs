using System.Collections.Concurrent;
using MarketPulse.Domain.Abstractions;
using MarketPulse.Domain.Models;

namespace MarketPulse.Infrastructure.Deduplication;

public sealed class RecentPrintGuard : IDupeGuard
{
    private readonly ConcurrentDictionary<PrintKey, long> seen = new();
    private readonly long windowTicks;
    private long lastSweep;

    public RecentPrintGuard(TimeSpan window)
    {
        if (window <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(window));

        windowTicks = window.Ticks;
        lastSweep = DateTime.UtcNow.Ticks;
    }

    public bool Admit(PricePrint print)
    {
        var key = PrintKey.From(print);
        var now = DateTime.UtcNow.Ticks;
        var expiresAt = now + windowTicks;

        while (true)
        {
            if (seen.TryAdd(key, expiresAt))
            {
                MaybeSweep(now);
                return true;
            }

            if (!seen.TryGetValue(key, out var existing))
                continue;

            if (existing > now)
                return false;

            if (seen.TryUpdate(key, expiresAt, existing))
            {
                MaybeSweep(now);
                return true;
            }
        }
    }

    private void MaybeSweep(long now)
    {
        var previous = Interlocked.Read(ref lastSweep);
        if (now - previous < TimeSpan.FromSeconds(5).Ticks)
            return;

        if (Interlocked.CompareExchange(ref lastSweep, now, previous) != previous)
            return;

        foreach (var pair in seen)
        {
            if (pair.Value <= now)
                seen.TryRemove(pair.Key, out _);
        }
    }

    private readonly record struct PrintKey(string Venue, string Symbol, decimal Price, decimal Size, long EventMs)
    {
        public static PrintKey From(PricePrint print) => new(
            print.Venue,
            print.Symbol,
            print.Price,
            print.Size,
            print.EventTime.ToUnixTimeMilliseconds());
    }
}
