using System.Text.Json;
using MarketPulse.Domain.Abstractions;
using MarketPulse.Domain.Models;

namespace MarketPulse.Infrastructure.Parsing;

public sealed class Birzha2Parser : IWireParser
{
    public string Shape => "birzha2";

    public bool TryParse(string venue, ReadOnlySpan<char> raw, out PricePrint print)
    {
        print = null!;
        try
        {
            using var doc = JsonDocument.Parse(raw.ToString());
            var root = doc.RootElement;

            if (!root.TryGetProperty("sym", out var symEl) ||
                !root.TryGetProperty("px", out var pxEl) ||
                !root.TryGetProperty("qty", out var qtyEl) ||
                !root.TryGetProperty("epochMs", out var epochEl))
                return false;

            var symbol = symEl.GetString();
            if (string.IsNullOrWhiteSpace(symbol))
                return false;

            if (!pxEl.TryGetDecimal(out var price))
                return false;

            if (!qtyEl.TryGetDecimal(out var size))
                return false;

            if (!epochEl.TryGetInt64(out var epochMs))
                return false;

            print = new PricePrint(venue, symbol, price, size, DateTimeOffset.FromUnixTimeMilliseconds(epochMs));
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
