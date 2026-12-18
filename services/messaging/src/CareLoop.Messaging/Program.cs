using CareLoop.Markets;
using CareLoop.Messaging.Api;
using CareLoop.Messaging.Infrastructure;
using CareLoop.Platform;
using Microsoft.AspNetCore.DataProtection;
using Wolverine;

if (await HealthProbe.RunIfRequestedAsync(args) is { } probeExitCode)
{
    return probeExitCode;
}

var builder = WebApplication.CreateBuilder(args);
builder.AddCareLoopService<MessagingDb>(new CareLoopServiceOptions
{
    ServiceName = "messaging",
    Inbox = new Inbox(Subscriptions.Queue, Subscriptions.Exchanges),
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(MarketPack.Current());
// Keys persist in the database so a restarted container can still read the numbers it stored.
builder.Services.AddDataProtection().SetApplicationName("careloop-messaging").PersistKeysToDbContext<MessagingDb>();
builder.Services.AddSingleton<Phones>();
builder.Services.AddScoped<Sender>();
builder.Services.AddScoped<CareDesk>();
// Africa's Talking: sandbox host and username by default; nothing is sent until AfricasTalking:ApiKey is set (ADR 0006).
builder.Services.Configure<AfricasTalkingOptions>(builder.Configuration.GetSection(AfricasTalkingOptions.Section));
builder.Services.AddHttpClient<AfricasTalkingGateway>(http => http.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddHostedService<GatewayDispatcher>();
// The typed HTTP client is built by a factory Wolverine cannot inline, so handlers that need the desk resolve it from the container.
builder.Services.ConfigureWolverine(opts => opts.CodeGeneration.AlwaysUseServiceLocationFor<CareDesk>());

var app = builder.Build();
app.MapCareLoopDefaults().MapMessagingApi();
app.MapSimulator();
app.MapCarePage();

await app.RunAsync();
return 0;

public partial class Program;

public static class Subscriptions
{
    public const string Queue = "messaging.inbox";
    public static readonly string[] Exchanges = ["careloop.loops", "careloop.openmrs-integration"];
}
