using MarketPulse.Domain.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MarketPulse.Application.Services;

public sealed class PulseWorker : BackgroundService
{
    private readonly IQuoteSink sink;
    private readonly CollectLoop collectLoop;
    private readonly ILogger<PulseWorker> log;
    private readonly IHostApplicationLifetime lifetime;

    public PulseWorker(
        IQuoteSink sink,
        CollectLoop collectLoop,
        ILogger<PulseWorker> log,
        IHostApplicationLifetime lifetime)
    {
        this.sink = sink;
        this.collectLoop = collectLoop;
        this.log = log;
        this.lifetime = lifetime;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await sink.EnsureCreatedAsync(stoppingToken);
            log.LogInformation("started");
            await collectLoop.RunAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            log.LogCritical(ex, "fatal");
            lifetime.StopApplication();
            throw;
        }
        finally
        {
            log.LogInformation("stopped");
        }
    }
}
