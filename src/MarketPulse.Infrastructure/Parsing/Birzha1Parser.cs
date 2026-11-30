using System.Globalization;
using System.Text.Json;
using MarketPulse.Domain.Abstractions;
using MarketPulse.Domain.Models;

namespace MarketPulse.Infrastructure.Parsing;

public sealed class Birzha1Parser : IWireParser
{
    public string Shape => "birzha1";

    public bool TryParse(string venue, ReadOnlySpan<char> raw, out PricePrint print)
    {
        print = null!;
        try
        {
            using var doc = JsonDocument.Parse(raw.ToString());
            var root = doc.RootElement;

            if (!root.TryGetProperty("instrument", out var instrumentEl) ||
                !root.TryGetProperty("last", out var lastEl) ||
                !root.TryGetProperty("size", out var sizeEl) ||
                !root.TryGetProperty("eventTime", out var timeEl))
                return false;

            var symbol = instrumentEl.GetString();
            if (string.IsNullOrWhiteSpace(symbol))
                return false;

            if (!decimal.TryParse(lastEl.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var price))
                return false;

            if (!sizeEl.TryGetDecimal(out var size))
                return false;

            if (!DateTimeOffset.TryParse(timeEl.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var eventTime))
                return false;

            print = new PricePrint(venue, symbol, price, size, eventTime.ToUniversalTime());
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
