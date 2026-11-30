using MarketPulse.Application.DependencyInjection;
using MarketPulse.Infrastructure.DependencyInjection;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddMarketPulseInfrastructure(builder.Configuration);
builder.Services.AddMarketPulseApplication();

await builder.Build().RunAsync();
