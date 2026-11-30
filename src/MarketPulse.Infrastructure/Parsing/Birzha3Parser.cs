using System.Globalization;
using System.Text.Json;
using MarketPulse.Domain.Abstractions;
using MarketPulse.Domain.Models;

namespace MarketPulse.Infrastructure.Parsing;

public sealed class Birzha3Parser : IWireParser
{
    public string Shape => "birzha3";

    public bool TryParse(string venue, ReadOnlySpan<char> raw, out PricePrint print)
    {
        print = null!;
        try
        {
            using var doc = JsonDocument.Parse(raw.ToString());
            var root = doc.RootElement;

            if (!root.TryGetProperty("book", out var book) ||
                !root.TryGetProperty("stamped", out var stampedEl))
                return false;

            if (!book.TryGetProperty("pair", out var pairEl) ||
                !book.TryGetProperty("mark", out var markEl) ||
                !book.TryGetProperty("amount", out var amountEl))
                return false;

            var symbol = pairEl.GetString();
            if (string.IsNullOrWhiteSpace(symbol))
                return false;

            if (!markEl.TryGetDecimal(out var price))
                return false;

            if (!decimal.TryParse(amountEl.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var size))
                return false;

            var stamped = stampedEl.GetString();
            if (string.IsNullOrWhiteSpace(stamped))
                return false;

            if (!DateTime.TryParseExact(
                    stamped,
                    "yyyyMMddHHmmssfff",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var dt))
                return false;

            print = new PricePrint(venue, symbol, price, size, new DateTimeOffset(dt, TimeSpan.Zero));
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
