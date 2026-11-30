using MarketPulse.Domain.Abstractions;
using MarketPulse.Domain.Options;
using MarketPulse.Infrastructure.Deduplication;
using MarketPulse.Infrastructure.Networking;
using MarketPulse.Infrastructure.Parsing;
using MarketPulse.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MarketPulse.Infrastructure.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMarketPulseInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<PulseSettings>(configuration.GetSection(PulseSettings.Section));

        var conn = configuration.GetSection(PulseSettings.Section)["pgConn"]
            ?? "Host=localhost;Port=5433;Database=ticks;Username=aggregator;Password=aggregator";

        services.AddDbContextFactory<TickDbContext>(opt => opt.UseNpgsql(conn));

        services.AddSingleton<IWireParser, Birzha1Parser>();
        services.AddSingleton<IWireParser, Birzha2Parser>();
        services.AddSingleton<IWireParser, Birzha3Parser>();

        services.AddSingleton<IDupeGuard>(sp =>
        {
            var cfg = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<PulseSettings>>().Value;
            return new RecentPrintGuard(TimeSpan.FromSeconds(cfg.dupeWindowSec));
        });

        services.AddSingleton<IQuoteSink, EfQuoteSink>();
        services.AddSingleton<IVenueFeedFactory, VenueFeedFactory>();

        return services;
    }
}
