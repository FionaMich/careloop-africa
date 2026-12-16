using CareLoop.Markets;
using CareLoop.Messaging.Api;
using CareLoop.Messaging.Infrastructure;
using CareLoop.Platform;
using Microsoft.AspNetCore.DataProtection;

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

var app = builder.Build();
app.MapCareLoopDefaults().MapMessagingApi();
app.MapSimulator();

await app.RunAsync();
return 0;

public partial class Program;

public static class Subscriptions
{
    public const string Queue = "messaging.inbox";
    public static readonly string[] Exchanges = ["careloop.loops", "careloop.openmrs-integration"];
}
