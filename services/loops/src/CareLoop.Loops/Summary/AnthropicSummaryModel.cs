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
    /// <summary>Escalation forensics: reads a loop's step trail and drafts where it stalled and why (call card stall-review.md).</summary>
    public string StallReview { get; set; } = "claude-opus-5-5";
    /// <summary>The nosy reader in the discretion red team: many cheap reads, then one sharp one (call card discretion-red-team.md).</summary>
    public string RedTeam { get; set; } = "claude-haiku-5-5";
    public string RedTeamStrong { get; set; } = "claude-opus-5-5";
    /// <summary>The patient helper answers from the patient guide only (call card patient-helper.md).</summary>
    public string PatientHelper { get; set; } = "claude-opus-5-5";
    /// <summary>The consult scribe structures a nurse's account of a visit (call card consult-scribe.md).</summary>
    public string ConsultScribe { get; set; } = "claude-opus-5-5";
    /// <summary>US dollars this service may spend on model calls per UTC day. Over it, every AI feature serves its fallback.</summary>
    public decimal DailyBudgetUsd { get; set; } = 5m;
    public string ModelFor(string role) => role switch
    {
        "stall-review" => StallReview,
        "red-team" => RedTeam,
        "red-team-strong" => RedTeamStrong,
        "patient-helper" => PatientHelper,
        "consult-scribe" => ConsultScribe,
        _ => LoopSummary,
    };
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
