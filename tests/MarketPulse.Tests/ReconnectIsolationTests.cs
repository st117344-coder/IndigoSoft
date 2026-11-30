using System.Net;
using System.Net.WebSockets;
using System.Text;
using MarketPulse.Domain.Options;
using MarketPulse.Infrastructure.Networking;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using Assert = NUnit.Framework.Legacy.ClassicAssert;

namespace MarketPulse.Tests;

public class ReconnectIsolationTests
{
    [Test]
    public async Task One_source_drop_does_not_stop_another()
    {
        var left = new FakeVenue();
        var right = new FakeVenue();
        await left.StartAsync();
        await right.StartAsync();

        try
        {
            var opts = Microsoft.Extensions.Options.Options.Create(new PulseSettings
            {
                quietLimitSec = 2,
                retryStartMs = 100,
                retryCapMs = 300
            });

            var leftHits = 0;
            var rightHits = 0;
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));

            var leftLoop = new SourceSocketLoop(
                new VenueLink { id = "birzha1", url = left.WsUrl, shape = "birzha1" },
                opts,
                NullLogger.Instance);

            var rightLoop = new SourceSocketLoop(
                new VenueLink { id = "birzha2", url = right.WsUrl, shape = "birzha2" },
                opts,
                NullLogger.Instance);

            var leftTask = leftLoop.RunAsync((_, _) =>
            {
                Interlocked.Increment(ref leftHits);
                return ValueTask.CompletedTask;
            }, cts.Token);

            var rightTask = rightLoop.RunAsync((_, _) =>
            {
                Interlocked.Increment(ref rightHits);
                return ValueTask.CompletedTask;
            }, cts.Token);

            await WaitUntil(() => left.Connected && right.Connected, TimeSpan.FromSeconds(3));

            left.StartSending("L", 40);
            right.StartSending("R", 40);

            await WaitUntil(() => Volatile.Read(ref leftHits) > 5 && Volatile.Read(ref rightHits) > 5, TimeSpan.FromSeconds(3));

            var rightBefore = Volatile.Read(ref rightHits);
            await left.KillClientsAsync();
            await Task.Delay(600);
            var rightAfter = Volatile.Read(ref rightHits);

            Assert.Greater(rightAfter, rightBefore);

            await WaitUntil(() => Volatile.Read(ref leftHits) > 10, TimeSpan.FromSeconds(4));

            cts.Cancel();
            await Task.WhenAny(Task.WhenAll(leftTask, rightTask), Task.Delay(2000));
        }
        finally
        {
            await left.DisposeAsync();
            await right.DisposeAsync();
        }
    }

    private static async Task WaitUntil(Func<bool> cond, TimeSpan timeout)
    {
        var start = DateTime.UtcNow;
        while (DateTime.UtcNow - start < timeout)
        {
            if (cond())
                return;
            await Task.Delay(50);
        }

        throw new TimeoutException();
    }

    private sealed class FakeVenue : IAsyncDisposable
    {
        private HttpListener? listener;
        private CancellationTokenSource? cts;
        private Task? loop;
        private readonly List<WebSocket> sockets = [];
        private readonly object gate = new();
        private int port;

        public string WsUrl => $"ws://127.0.0.1:{port}/";

        public bool Connected
        {
            get
            {
                lock (gate)
                    return sockets.Any(s => s.State == WebSocketState.Open);
            }
        }

        public async Task StartAsync()
        {
            Exception? last = null;
            for (var i = 0; i < 20; i++)
            {
                port = Random.Shared.Next(18000, 28000);
                listener = new HttpListener();
                listener.Prefixes.Add($"http://127.0.0.1:{port}/");
                try
                {
                    listener.Start();
                    last = null;
                    break;
                }
                catch (Exception ex)
                {
                    last = ex;
                    listener.Close();
                    listener = null;
                }
            }

            if (listener == null)
                throw new InvalidOperationException("bind failed", last);

            cts = new CancellationTokenSource();
            loop = AcceptLoop(cts.Token);
            await Task.Yield();
        }

        private async Task AcceptLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                HttpListenerContext ctx;
                try
                {
                    ctx = await listener!.GetContextAsync().WaitAsync(ct);
                }
                catch
                {
                    break;
                }

                if (!ctx.Request.IsWebSocketRequest)
                {
                    ctx.Response.StatusCode = 400;
                    ctx.Response.Close();
                    continue;
                }

                var ws = await ctx.AcceptWebSocketAsync(null);
                lock (gate)
                    sockets.Add(ws.WebSocket);
            }
        }

        public void StartSending(string prefix, int intervalMs)
        {
            _ = Task.Run(async () =>
            {
                var n = 0;
                while (cts is { IsCancellationRequested: false })
                {
                    WebSocket[] snapshot;
                    lock (gate)
                        snapshot = sockets.Where(s => s.State == WebSocketState.Open).ToArray();

                    var payload = Encoding.UTF8.GetBytes($"{prefix}-{n++}");
                    foreach (var s in snapshot)
                    {
                        try
                        {
                            await s.SendAsync(payload, WebSocketMessageType.Text, true, cts.Token);
                        }
                        catch
                        {
                        }
                    }

                    try
                    {
                        await Task.Delay(intervalMs, cts.Token);
                    }
                    catch
                    {
                        break;
                    }
                }
            });
        }

        public async Task KillClientsAsync()
        {
            WebSocket[] snapshot;
            lock (gate)
                snapshot = sockets.ToArray();

            foreach (var s in snapshot)
            {
                try { s.Abort(); } catch { }
            }

            lock (gate)
                sockets.Clear();

            await Task.Delay(50);
        }

        public async ValueTask DisposeAsync()
        {
            cts?.Cancel();
            cts?.Dispose();

            try
            {
                listener?.Stop();
                listener?.Close();
            }
            catch
            {
            }

            if (loop != null)
            {
                try { await loop; } catch { }
            }
        }
    }
}
