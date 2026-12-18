using Anthropic;
using CareLoop.Loops.Api;
using CareLoop.Loops.Infrastructure;
using CareLoop.Loops.Knowledge;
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
var anthropic = string.IsNullOrWhiteSpace(apiKey) || modelOptions.Provider != "anthropic" ? null : new AnthropicClient { ApiKey = apiKey, Timeout = TimeSpan.FromSeconds(60), MaxRetries = 1 };
builder.Services.AddSingleton<ILoopSummaryModel>(_ => anthropic is null ? new UnavailableSummaryModel() : new AnthropicSummaryModel(anthropic, modelOptions));
builder.Services.AddSingleton<IJsonModel>(_ => anthropic is null ? new UnavailableJsonModel() : new AnthropicJsonModel(anthropic, modelOptions));
builder.Services.AddScoped<AiBudget>();

// Retrieval: guideline passages embedded and stored per market. Local hashing and memory by default; Qdrant in Compose; Voyage only with a key.
var knowledge = builder.Configuration.GetSection(KnowledgeOptions.Section).Get<KnowledgeOptions>() ?? new KnowledgeOptions();
builder.Services.AddSingleton(knowledge);
var voyageKey = builder.Configuration["Voyage:ApiKey"] ?? builder.Configuration["VOYAGE_API_KEY"];
if (knowledge.Embedder == "voyage" && !string.IsNullOrWhiteSpace(voyageKey))
{
    var voyage = builder.Configuration.GetSection("Voyage").Get<VoyageOptions>() ?? new VoyageOptions();
    builder.Services.AddSingleton(voyage);
    builder.Services.AddHttpClient<IEmbedder, VoyageEmbedder>(c => { c.BaseAddress = new Uri(voyage.BaseUrl); c.DefaultRequestHeaders.Authorization = new("Bearer", voyageKey); c.Timeout = TimeSpan.FromSeconds(30); });
}
else
{
    builder.Services.AddSingleton<IEmbedder>(new HashedEmbedder());
}

if (!string.IsNullOrWhiteSpace(knowledge.QdrantUrl))
{
    builder.Services.AddHttpClient<IVectorIndex, QdrantIndex>(c => { c.BaseAddress = new Uri(knowledge.QdrantUrl.TrimEnd('/') + "/"); c.Timeout = TimeSpan.FromSeconds(30); });
}
else
{
    builder.Services.AddSingleton<IVectorIndex>(new InMemoryIndex());
}

builder.Services.AddSingleton<GuidelineRetriever>();
builder.Services.AddHostedService<GuidelineIndexer>();

var app = builder.Build();
app.MapCareLoopDefaults().MapLoopsApi();
app.MapWorklistPage();
app.MapAiPages();

await app.RunAsync();
return 0;

public partial class Program;

public static class Subscriptions
{
    public const string Queue = "loops.inbox";
    public static readonly string[] Exchanges = ["careloop.openmrs-integration", "careloop.community", "careloop.messaging", "careloop.patient-api"];
}
