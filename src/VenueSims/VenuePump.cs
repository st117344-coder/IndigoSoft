using System.Collections.Concurrent;
using System.Globalization;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace VenueSims;

public sealed class VenuePump
{
    private static readonly string[] symbols = ["AAA", "BBB", "CCC"];
    private static readonly JsonSerializerOptions jsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly ConcurrentDictionary<Guid, WebSocket> clients = new();
    private readonly Random rng = new();
    private readonly Dictionary<string, decimal> lastPrice = new();
    private readonly object priceGate = new();
    private string? lastPayload;

    public VenuePump(string venueId, WireShape shape, int ratePerSec)
    {
        VenueId = venueId;
        Shape = shape;
        RatePerSec = ratePerSec;

        foreach (var s in symbols)
            lastPrice[s] = 100m + rng.Next(1, 500);
    }

    public string VenueId { get; }
    public WireShape Shape { get; }
    public int RatePerSec { get; }
    public bool ReplayDupes { get; set; }
    public bool HoldTraffic { get; set; }
    public int LiveClients => clients.Count;

    public object Status() => new
    {
        venueId = VenueId,
        shape = Shape.ToString(),
        clients = LiveClients,
        ratePerSec = RatePerSec,
        replayDupes = ReplayDupes,
        holdTraffic = HoldTraffic
    };

    public void DropEveryone()
    {
        foreach (var kv in clients)
        {
            try
            {
                if (kv.Value.State == WebSocketState.Open)
                    kv.Value.Abort();
            }
            catch
            {
            }
        }
    }

    public async Task HandleClientAsync(WebSocket socket, CancellationToken ct)
    {
        var id = Guid.NewGuid();
        clients[id] = socket;

        var send = PushLoopAsync(socket, ct);
        var recv = DrainIncomingAsync(socket, ct);

        try
        {
            await Task.WhenAny(send, recv);
        }
        finally
        {
            clients.TryRemove(id, out _);

            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                try
                {
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
                }
                catch
                {
                }
            }
        }
    }

    private async Task PushLoopAsync(WebSocket socket, CancellationToken ct)
    {
        var delayMs = Math.Max(1, 1000 / Math.Max(1, RatePerSec));

        while (!ct.IsCancellationRequested && socket.State == WebSocketState.Open)
        {
            if (HoldTraffic)
            {
                await Task.Delay(200, ct);
                continue;
            }

            string payload;
            if (ReplayDupes && lastPayload != null && rng.NextDouble() < 0.35)
            {
                payload = lastPayload;
            }
            else
            {
                payload = BuildPayload();
                lastPayload = payload;
            }

            var bytes = Encoding.UTF8.GetBytes(payload);
            try
            {
                await socket.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (WebSocketException)
            {
                break;
            }

            try
            {
                await Task.Delay(delayMs, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private static async Task DrainIncomingAsync(WebSocket socket, CancellationToken ct)
    {
        var buf = new byte[256];
        while (!ct.IsCancellationRequested && socket.State == WebSocketState.Open)
        {
            try
            {
                var result = await socket.ReceiveAsync(buf, ct);
                if (result.MessageType == WebSocketMessageType.Close)
                    break;
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (WebSocketException)
            {
                break;
            }
        }
    }

    private string BuildPayload()
    {
        var symbol = symbols[rng.Next(symbols.Length)];
        decimal price;
        decimal volume;

        lock (priceGate)
        {
            var prev = lastPrice[symbol];
            var delta = (decimal)(rng.NextDouble() * 2.0 - 1.0);
            price = Math.Round(Math.Max(1m, prev + delta), 4);
            lastPrice[symbol] = price;
            volume = Math.Round((decimal)(rng.NextDouble() * 5 + 0.01), 4);
        }

        var now = DateTimeOffset.UtcNow;

        return Shape switch
        {
            WireShape.Birzha1 => JsonSerializer.Serialize(new
            {
                instrument = symbol,
                last = price.ToString(CultureInfo.InvariantCulture),
                size = volume,
                eventTime = now.ToString("O")
            }, jsonOpts),

            WireShape.Birzha2 => JsonSerializer.Serialize(new
            {
                sym = symbol,
                px = price,
                qty = volume,
                epochMs = now.ToUnixTimeMilliseconds()
            }, jsonOpts),

            WireShape.Birzha3 => JsonSerializer.Serialize(new
            {
                book = new
                {
                    pair = symbol,
                    mark = price,
                    amount = volume.ToString(CultureInfo.InvariantCulture)
                },
                stamped = now.UtcDateTime.ToString("yyyyMMddHHmmssfff")
            }, jsonOpts),

            _ => throw new InvalidOperationException("unknown shape")
        };
    }
}
