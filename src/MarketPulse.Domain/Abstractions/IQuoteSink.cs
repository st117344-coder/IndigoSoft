using MarketPulse.Domain.Models;

namespace MarketPulse.Domain.Abstractions;

public interface IQuoteSink
{
    Task EnsureCreatedAsync(CancellationToken ct);
    Task SaveManyAsync(IReadOnlyList<PricePrint> batch, CancellationToken ct);
}
