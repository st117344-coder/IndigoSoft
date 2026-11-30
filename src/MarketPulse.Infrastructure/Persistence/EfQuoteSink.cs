using MarketPulse.Domain.Abstractions;
using MarketPulse.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MarketPulse.Infrastructure.Persistence;

public sealed class EfQuoteSink : IQuoteSink
{
    private readonly IDbContextFactory<TickDbContext> dbFactory;
    private readonly ILogger<EfQuoteSink> log;

    public EfQuoteSink(IDbContextFactory<TickDbContext> dbFactory, ILogger<EfQuoteSink> log)
    {
        this.dbFactory = dbFactory;
        this.log = log;
    }

    public async Task EnsureCreatedAsync(CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.Database.EnsureCreatedAsync(ct);
        log.LogInformation("db ready");
    }

    public async Task SaveManyAsync(IReadOnlyList<PricePrint> batch, CancellationToken ct)
    {
        if (batch.Count == 0)
            return;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        db.ChangeTracker.AutoDetectChangesEnabled = false;

        var now = DateTimeOffset.UtcNow;
        var rows = new List<TickEntity>(batch.Count);
        for (var i = 0; i < batch.Count; i++)
        {
            var p = batch[i];
            rows.Add(new TickEntity
            {
                Source = p.Venue,
                Ticker = p.Symbol,
                Price = p.Price,
                Volume = p.Size,
                TickTime = p.EventTime,
                ReceivedAt = now
            });
        }

        db.Ticks.AddRange(rows);
        await db.SaveChangesAsync(ct);
    }
}
