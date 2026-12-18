namespace CareLoop.Loops.Summary;

/// <summary>
/// What a call cost, from the token counts the API returns. Prices are Anthropic's first-party rates in US dollars per
/// million tokens, as published on 3 November 2026; the README's AI section carries the same table, so change both.
/// An unknown model is priced at the Opus rate, so the budget errs on the side of stopping early.
/// </summary>
public static class AiCosts
{
    public static readonly IReadOnlyDictionary<string, (decimal Input, decimal Output)> PerMillionTokens = new Dictionary<string, (decimal, decimal)>
    {
        ["claude-opus-5-5"] = (4m, 20m),
        ["claude-opus-5"] = (5m, 25m),
        ["claude-sonnet-5-5"] = (2m, 10m),
        ["claude-haiku-5-5"] = (0.10m, 0.50m),
    };

    public static decimal Usd(string model, int inputTokens, int outputTokens)
    {
        var (input, output) = PerMillionTokens.TryGetValue(Family(model), out var price) ? price : PerMillionTokens["claude-opus-5-5"];
        return (inputTokens * input + outputTokens * output) / 1_000_000m;
    }

    /// <summary>The API may answer with a dated id such as claude-opus-5-5-20260401; the price is per family.</summary>
    public static string Family(string model) =>
        PerMillionTokens.Keys.OrderByDescending(k => k.Length).FirstOrDefault(k => model.StartsWith(k, StringComparison.OrdinalIgnoreCase)) ?? model;
}
