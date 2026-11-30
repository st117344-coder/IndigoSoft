namespace MarketPulse.Infrastructure.Persistence;

public class TickEntity
{
    public long Id { get; set; }
    public string Source { get; set; } = "";
    public string Ticker { get; set; } = "";
    public decimal Price { get; set; }
    public decimal Volume { get; set; }
    public DateTimeOffset TickTime { get; set; }
    public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.UtcNow;
}
