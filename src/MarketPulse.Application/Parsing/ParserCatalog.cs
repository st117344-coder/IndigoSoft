using MarketPulse.Domain.Abstractions;

namespace MarketPulse.Application.Parsing;

public sealed class ParserCatalog
{
    private readonly Dictionary<string, IWireParser> byShape;

    public ParserCatalog(IEnumerable<IWireParser> parsers)
    {
        byShape = parsers.ToDictionary(p => p.Shape, StringComparer.OrdinalIgnoreCase);
    }

    public IWireParser ForShape(string shape)
    {
        if (byShape.TryGetValue(shape, out var parser))
            return parser;

        throw new InvalidOperationException($"no parser for shape '{shape}'");
    }
}
