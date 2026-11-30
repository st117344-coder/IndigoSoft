namespace MarketPulse.Domain.Models;

public sealed record PricePrint(
    string Venue,
    string Symbol,
    decimal Price,
    decimal Size,
    DateTimeOffset EventTime);
