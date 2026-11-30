using MarketPulse.Domain.Abstractions;
using MarketPulse.Domain.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MarketPulse.Infrastructure.Networking;

public sealed class VenueFeedFactory : IVenueFeedFactory
{
    private readonly IOptions<PulseSettings> settings;
    private readonly ILoggerFactory logFactory;

    public VenueFeedFactory(IOptions<PulseSettings> settings, ILoggerFactory logFactory)
    {
        this.settings = settings;
        this.logFactory = logFactory;
    }

    public IVenueFeed Create(VenueLink link)
    {
        return new SourceSocketLoop(
            link,
            settings,
            logFactory.CreateLogger("feed." + link.id));
    }
}
