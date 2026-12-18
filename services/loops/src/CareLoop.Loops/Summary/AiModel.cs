using System.Diagnostics;
using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using CareLoop.Loops.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CareLoop.Loops.Summary;

/// <summary>One structured model call: a system prompt, one user message, a JSON schema the answer must match.</summary>
public interface IJsonModel
{
    bool IsConfigured { get; }
    Task<ModelCallResult> CompleteAsync(string model, string system, string user, Dictionary<string, JsonElement> schema, int maxTokens, CancellationToken ct);
}

public sealed class UnavailableJsonModel : IJsonModel
{
    public bool IsConfigured => false;
    public Task<ModelCallResult> CompleteAsync(string model, string system, string user, Dictionary<string, JsonElement> schema, int maxTokens, CancellationToken ct) => throw new InvalidOperationException("No model configured");
}

/// <summary>Claude through the official SDK with structured output, US-only processing and a token cap (ADR 0003).</summary>
public sealed class AnthropicJsonModel(AnthropicClient client, SummaryModelOptions options) : IJsonModel
{
    public bool IsConfigured => true;

    public async Task<ModelCallResult> CompleteAsync(string model, string system, string user, Dictionary<string, JsonElement> schema, int maxTokens, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var parameters = new MessageCreateParams
        {
            Model = model,
            MaxTokens = maxTokens,
            InferenceGeo = options.InferenceGeo,
            System = system,
            Messages = [new UserMessageParam { Content = user }],
            OutputConfig = new OutputConfig { Effort = Effort.Low, Format = new JsonOutputFormat { Schema = schema } },
        };
        Message response;
        try
        {
            response = await client.Messages.Create(parameters, cancellationToken: ct);
        }
        catch (Exception e) when (e is AnthropicException or HttpRequestException or TaskCanceledException)
        {
            // The exception type names the failure; the message is never logged, so the prompt never is.
            throw new ModelUnavailableException(e.GetType().Name, e);
        }

        var text = string.Concat(response.Content.Select(b => b.TryPickText(out var t) ? t.Text : ""));
        return new ModelCallResult(text, response.Model.Raw(), options.Provider, options.InferenceGeo, (int)response.Usage.InputTokens, (int)response.Usage.OutputTokens, (int)watch.ElapsedMilliseconds);
    }
}

/// <summary>JSON schemas as the SDK wants them: a dictionary of JsonElement, with no extra properties allowed.</summary>
public static class Schemas
{
    public static Dictionary<string, JsonElement> Object(object properties, params string[] required) => new()
    {
        ["type"] = JsonSerializer.SerializeToElement("object"),
        ["properties"] = JsonSerializer.SerializeToElement(properties),
        ["required"] = JsonSerializer.SerializeToElement(required),
        ["additionalProperties"] = JsonSerializer.SerializeToElement(false),
    };
}

/// <summary>
/// The spend ledger: every model call lands in ai_events with its cost, and the day's total is checked before each new
/// call. The cap is per service per UTC day (Model:DailyBudgetUsd, 5 dollars unless configured). Over the cap, every
/// AI feature falls back the way it does when the model is down, and the worklist never notices (EC-AI-06).
/// </summary>
public sealed class AiBudget(LoopsDb db, SummaryModelOptions options, TimeProvider clock)
{
    public async Task<(decimal Spent, decimal Cap)> TodayAsync(CancellationToken ct)
    {
        var start = new DateTimeOffset(clock.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero);
        var spent = await db.AiEvents.Where(e => e.At >= start).SumAsync(e => e.CostUsd, ct);
        return (spent, options.DailyBudgetUsd);
    }

    public async Task<bool> HasRoomAsync(CancellationToken ct)
    {
        var (spent, cap) = await TodayAsync(ct);
        return spent < cap;
    }

    public AiEvent Record(string useCase, ModelCallResult result, string loopTokens, string decision, Guid? summaryId = null) =>
        new()
        {
            At = clock.GetUtcNow(), UseCase = useCase, Model = result.Model, Provider = result.Provider, Region = result.Region, LoopTokens = loopTokens,
            InputTokens = result.InputTokens, OutputTokens = result.OutputTokens, LatencyMs = result.LatencyMs, CostUsd = AiCosts.Usd(result.Model, result.InputTokens, result.OutputTokens),
            Decision = decision, SummaryId = summaryId,
        };
}
