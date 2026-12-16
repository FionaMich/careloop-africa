using Anthropic;
using CareLoop.Loops.Api;
using CareLoop.Loops.Infrastructure;
using CareLoop.Loops.Summary;
using CareLoop.Markets;
using CareLoop.Platform;

if (await HealthProbe.RunIfRequestedAsync(args) is { } probeExitCode)
{
    return probeExitCode;
}

var builder = WebApplication.CreateBuilder(args);
builder.AddCareLoopService<LoopsDb>(new CareLoopServiceOptions
{
    ServiceName = "loops",
    Inbox = new Inbox(Subscriptions.Queue, Subscriptions.Exchanges),
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(MarketPack.Current());
builder.Services.AddScoped<LoopCommands>();
builder.Services.AddHostedService<LoopClock>();

var modelOptions = builder.Configuration.GetSection(SummaryModelOptions.Section).Get<SummaryModelOptions>() ?? new SummaryModelOptions();
builder.Services.AddSingleton(modelOptions);
// The key comes from user-secrets or the environment, never from a file in the repository. Without it the panel shows the plain list.
var apiKey = builder.Configuration["Anthropic:ApiKey"] ?? builder.Configuration["ANTHROPIC_API_KEY"];
builder.Services.AddSingleton<ILoopSummaryModel>(_ => string.IsNullOrWhiteSpace(apiKey) || modelOptions.Provider != "anthropic"
    ? new UnavailableSummaryModel()
    : new AnthropicSummaryModel(new AnthropicClient { ApiKey = apiKey, Timeout = TimeSpan.FromSeconds(60), MaxRetries = 1 }, modelOptions));

var app = builder.Build();
app.MapCareLoopDefaults().MapLoopsApi();
app.MapWorklistPage();

await app.RunAsync();
return 0;

public partial class Program;

public static class Subscriptions
{
    public const string Queue = "loops.inbox";
    public static readonly string[] Exchanges = ["careloop.openmrs-integration", "careloop.community", "careloop.messaging", "careloop.patient-api"];
}
