using MarketPulse.Domain.Models;

namespace MarketPulse.Domain.Abstractions;

public interface IWireParser
{
    string Shape { get; }
    bool TryParse(string venue, ReadOnlySpan<char> raw, out PricePrint print);
}
