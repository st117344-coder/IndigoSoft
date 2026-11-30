using VenueSims;

var birzha1 = new VenuePump("birzha1", WireShape.Birzha1, 280);
var birzha2 = new VenuePump("birzha2", WireShape.Birzha2, 320);
var birzha3 = new VenuePump("birzha3", WireShape.Birzha3, 250);

var hosts = new[]
{
    StartVenue(5201, birzha1),
    StartVenue(5202, birzha2),
    StartVenue(5203, birzha3)
};

await Task.WhenAll(hosts);

static Task StartVenue(int port, VenuePump pump)
{
    var builder = WebApplication.CreateBuilder();
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
    builder.Logging.SetMinimumLevel(LogLevel.Warning);

    var app = builder.Build();
    app.UseWebSockets();

    app.MapGet("/status", () => Results.Ok(pump.Status()));

    app.MapPost("/break/drop", () =>
    {
        pump.DropEveryone();
        return Results.Ok(new { venueId = pump.VenueId, action = "drop" });
    });

    app.MapPost("/break/dupes", (bool on = true) =>
    {
        pump.ReplayDupes = on;
        return Results.Ok(new { venueId = pump.VenueId, replayDupes = on });
    });

    app.MapPost("/break/hold", (bool on = true) =>
    {
        pump.HoldTraffic = on;
        return Results.Ok(new { venueId = pump.VenueId, holdTraffic = on });
    });

    app.Map("/stream", async ctx =>
    {
        if (!ctx.WebSockets.IsWebSocketRequest)
        {
            ctx.Response.StatusCode = 400;
            await ctx.Response.WriteAsync("websocket expected");
            return;
        }

        using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
        await pump.HandleClientAsync(socket, ctx.RequestAborted);
    });

    return app.RunAsync();
}
