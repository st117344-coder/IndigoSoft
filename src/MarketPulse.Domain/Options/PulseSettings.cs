namespace MarketPulse.Domain.Options;

public sealed class PulseSettings
{
    public const string Section = "pulse";

    public string pgConn { get; set; } =
        "Host=localhost;Port=5433;Database=ticks;Username=aggregator;Password=aggregator";

    public int queueCapacity { get; set; } = 10000;
    public int flushSize { get; set; } = 200;
    public int flushEveryMs { get; set; } = 200;
    public int quietLimitSec { get; set; } = 8;
    public int retryStartMs { get; set; } = 500;
    public int retryCapMs { get; set; } = 15000;
    public int dupeWindowSec { get; set; } = 30;
    public int pgAttempts { get; set; } = 5;
    public int pgBackoffMs { get; set; } = 200;
    public int drainSec { get; set; } = 10;
    public int holdLimit { get; set; } = 50000;

    public List<VenueLink> venues { get; set; } = [];
}

public sealed class VenueLink
{
    public string id { get; set; } = "";
    public string url { get; set; } = "";
    public string shape { get; set; } = "";
}
