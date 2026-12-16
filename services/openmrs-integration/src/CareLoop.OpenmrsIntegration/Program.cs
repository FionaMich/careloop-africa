using CareLoop.OpenmrsIntegration.Api;
using CareLoop.OpenmrsIntegration.Infrastructure;
using CareLoop.Platform;

if (await HealthProbe.RunIfRequestedAsync(args) is { } probeExitCode)
{
    return probeExitCode;
}

var builder = WebApplication.CreateBuilder(args);
builder.AddCareLoopService<OpenmrsIntegrationDb>(new CareLoopServiceOptions { ServiceName = "openmrs-integration" });
builder.Services.AddSingleton(TimeProvider.System);
var openmrs = builder.Configuration.GetSection(OpenmrsOptions.Section).Get<OpenmrsOptions>() ?? new OpenmrsOptions();
builder.Services.AddSingleton(openmrs);
builder.Services.AddHttpClient<OpenmrsClient>(http => OpenmrsClient.Configure(http, openmrs));
builder.Services.AddScoped<PollPass>();
builder.Services.AddHostedService<Poller>();
builder.Services.AddOpenmrsMcp();

var app = builder.Build();
app.MapCareLoopDefaults().MapOpenmrsIntegrationApi();
app.MapOpenmrsMcp();

await app.RunAsync();
return 0;

public partial class Program;
