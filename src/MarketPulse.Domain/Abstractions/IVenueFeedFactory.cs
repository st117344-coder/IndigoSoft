using MarketPulse.Domain.Options;

namespace MarketPulse.Domain.Abstractions;

public interface IVenueFeedFactory
{
    IVenueFeed Create(VenueLink link);
}
