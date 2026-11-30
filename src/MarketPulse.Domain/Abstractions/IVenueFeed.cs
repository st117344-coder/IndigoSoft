namespace MarketPulse.Domain.Abstractions;

public interface IVenueFeed
{
    string VenueId { get; }
    string Shape { get; }
    Task RunAsync(Func<string, CancellationToken, ValueTask> onFrame, CancellationToken ct);
}
