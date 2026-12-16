using CareLoop.Markets;
using CareLoop.PatientApi.Api;
using CareLoop.PatientApi.Infrastructure;
using CareLoop.Platform;

if (await HealthProbe.RunIfRequestedAsync(args) is { } probeExitCode)
{
    return probeExitCode;
}

var builder = WebApplication.CreateBuilder(args);
builder.AddCareLoopService<PatientApiDb>(new CareLoopServiceOptions { ServiceName = "patient-api", Inbox = new Inbox("patient-api.inbox", "careloop.loops", "careloop.openmrs-integration") });
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<Sessions>();
builder.Services.AddSingleton(MarketPack.Current());
builder.Services.AddHttpClient("messaging", c => c.BaseAddress = new Uri(builder.Configuration["Messaging:BaseUrl"] ?? "http://localhost:8083"));

var app = builder.Build();
app.MapCareLoopDefaults().MapPatientApi();

await app.RunAsync();
return 0;

public partial class Program;
