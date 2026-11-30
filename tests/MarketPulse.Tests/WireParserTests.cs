using MarketPulse.Infrastructure.Parsing;
using NUnit.Framework;
using Assert = NUnit.Framework.Legacy.ClassicAssert;

namespace MarketPulse.Tests;

public class WireParserTests
{
    [Test]
    public void Birzha1_parses_string_price()
    {
        var parser = new Birzha1Parser();
        var ok = parser.TryParse(
            "birzha1",
            """{"instrument":"AAA","last":"42150.25","size":1.5,"eventTime":"2024-06-01T12:00:00.0000000Z"}""",
            out var print);

        Assert.IsTrue(ok);
        Assert.AreEqual("birzha1", print.Venue);
        Assert.AreEqual("AAA", print.Symbol);
        Assert.AreEqual(42150.25m, print.Price);
        Assert.AreEqual(1.5m, print.Size);
        Assert.AreEqual(DateTimeOffset.Parse("2024-06-01T12:00:00Z"), print.EventTime);
    }

    [Test]
    public void Birzha2_parses_compact_fields()
    {
        var parser = new Birzha2Parser();
        var ok = parser.TryParse(
            "birzha2",
            """{"sym":"BBB","px":3500.1,"qty":0.25,"epochMs":1717243200000}""",
            out var print);

        Assert.IsTrue(ok);
        Assert.AreEqual("BBB", print.Symbol);
        Assert.AreEqual(3500.1m, print.Price);
        Assert.AreEqual(0.25m, print.Size);
        Assert.AreEqual(DateTimeOffset.FromUnixTimeMilliseconds(1717243200000), print.EventTime);
    }

    [Test]
    public void Birzha3_parses_nested()
    {
        var parser = new Birzha3Parser();
        var ok = parser.TryParse(
            "birzha3",
            """{"book":{"pair":"CCC","mark":145.5,"amount":"3.2"},"stamped":"20240601120000123"}""",
            out var print);

        Assert.IsTrue(ok);
        Assert.AreEqual("CCC", print.Symbol);
        Assert.AreEqual(145.5m, print.Price);
        Assert.AreEqual(3.2m, print.Size);
        Assert.AreEqual(new DateTimeOffset(2024, 6, 1, 12, 0, 0, 123, TimeSpan.Zero), print.EventTime);
    }

    [Test]
    public void Birzha1_rejects_bad_json()
    {
        var parser = new Birzha1Parser();
        Assert.IsFalse(parser.TryParse("birzha1", "{broken", out _));
    }
}
