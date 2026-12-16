using System.Diagnostics;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;

namespace CareLoop.Loops.Summary;

public sealed class SummaryModelOptions
{
    public const string Section = "Model";
    public string Provider { get; set; } = "anthropic";
    public string InferenceGeo { get; set; } = "us";
    public string LoopSummary { get; set; } = "claude-opus-5-5";
    public int MaxTokens { get; set; } = 400;
    public string ModelFor(string role) => role == "loop-summary" ? LoopSummary : LoopSummary;
}

/// <summary>Claude through the official SDK. One call, US-only processing, a token cap, synthetic data only (ADR 0003).</summary>
public sealed class AnthropicSummaryModel(AnthropicClient client, SummaryModelOptions options) : ILoopSummaryModel
{
    public bool IsConfigured => true;

    public async Task<ModelCallResult> SummariseAsync(SummaryInput input, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var parameters = new MessageCreateParams
        {
            Model = options.ModelFor("loop-summary"),
            MaxTokens = options.MaxTokens,
            InferenceGeo = options.InferenceGeo,
            System = LoopSummaryGuard.System,
            Messages = [new UserMessageParam { Content = LoopSummaryGuard.UserMessage(input) }],
            OutputConfig = new OutputConfig { Effort = Effort.Low },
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

public sealed class ModelUnavailableException(string reason, Exception inner) : Exception($"Model unavailable: {reason}", inner);
