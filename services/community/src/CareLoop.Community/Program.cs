using CareLoop.Community.Api;
using CareLoop.Community.Infrastructure;
using CareLoop.Platform;

if (await HealthProbe.RunIfRequestedAsync(args) is { } probeExitCode)
{
    return probeExitCode;
}

var builder = WebApplication.CreateBuilder(args);
builder.AddCareLoopService<CommunityDb>(new CareLoopServiceOptions { ServiceName = "community", Inbox = new Inbox("community.inbox", "careloop.loops") });
builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();
app.MapCareLoopDefaults().MapCommunityApi();

await app.RunAsync();
return 0;

public partial class Program;
