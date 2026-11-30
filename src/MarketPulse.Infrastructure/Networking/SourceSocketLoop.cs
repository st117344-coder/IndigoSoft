using System.Net.WebSockets;
using System.Text;
using MarketPulse.Domain.Abstractions;
using MarketPulse.Domain.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MarketPulse.Infrastructure.Networking;

public sealed class SourceSocketLoop : IVenueFeed
{
    private readonly VenueLink link;
    private readonly PulseSettings settings;
    private readonly ILogger log;

    public SourceSocketLoop(VenueLink link, IOptions<PulseSettings> settings, ILogger log)
    {
        this.link = link;
        this.settings = settings.Value;
        this.log = log;
    }

    public string VenueId => link.id;
    public string Shape => link.shape;

    public async Task RunAsync(Func<string, CancellationToken, ValueTask> onFrame, CancellationToken ct)
    {
        var delay = settings.retryStartMs;

        while (!ct.IsCancellationRequested)
        {
            using var socket = new ClientWebSocket();
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);

            try
            {
                log.LogInformation("{Venue}: connecting {Url}", link.id, link.url);
                await socket.ConnectAsync(new Uri(link.url), linked.Token);
                log.LogInformation("{Venue}: connected", link.id);
                delay = settings.retryStartMs;

                await ReadLoopAsync(socket, onFrame, linked);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "{Venue}: disconnected", link.id);
            }
            finally
            {
                linked.Cancel();
                await CloseQuietAsync(socket);
            }

            if (ct.IsCancellationRequested)
                break;

            log.LogInformation("{Venue}: reconnect in {Delay} ms", link.id, delay);

            try
            {
                await Task.Delay(delay, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            delay = Math.Min(delay * 2, settings.retryCapMs);
        }
    }

    private async Task ReadLoopAsync(
        ClientWebSocket socket,
        Func<string, CancellationToken, ValueTask> onFrame,
        CancellationTokenSource linked)
    {
        var buffer = new byte[8192];
        var quiet = TimeSpan.FromSeconds(settings.quietLimitSec);

        while (socket.State == WebSocketState.Open && !linked.IsCancellationRequested)
        {
            using var quietCts = CancellationTokenSource.CreateLinkedTokenSource(linked.Token);
            quietCts.CancelAfter(quiet);

            WebSocketReceiveResult result;
            using var ms = new MemoryStream();

            try
            {
                do
                {
                    result = await socket.ReceiveAsync(buffer, quietCts.Token);
                    if (result.MessageType == WebSocketMessageType.Close)
                        return;

                    ms.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);
            }
            catch (OperationCanceledException) when (!linked.IsCancellationRequested)
            {
                log.LogWarning("{Venue}: idle timeout, reconnecting", link.id);
                return;
            }

            if (result.MessageType != WebSocketMessageType.Text)
                continue;

            var text = Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
            await onFrame(text, linked.Token);
        }
    }

    private static async Task CloseQuietAsync(ClientWebSocket socket)
    {
        try
        {
            if (socket.State == WebSocketState.Open)
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
        }
        catch
        {
        }
    }
}
