using MarketPulse.Application.Parsing;
using MarketPulse.Application.Services;
using MarketPulse.Application.Stats;
using Microsoft.Extensions.DependencyInjection;

namespace MarketPulse.Application.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMarketPulseApplication(this IServiceCollection services)
    {
        services.AddSingleton<PulseCounters>();
        services.AddSingleton<ParserCatalog>();
        services.AddSingleton<FlushWorker>();
        services.AddSingleton<CollectLoop>();
        services.AddHostedService<PulseWorker>();
        return services;
    }
}
