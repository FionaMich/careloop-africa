using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace CareLoop.Loops.Knowledge;

/// <summary>Turns text into a vector. Only guideline text and the allow-listed loop fields ever reach it (docs/ai-governance/model-calls/guideline-embedding.md).</summary>
public interface IEmbedder
{
    string Model { get; }
    string Provider { get; }
    string Region { get; }
    int Dimensions { get; }
    Task<float[][]> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct);
}

/// <summary>
/// The offline embedder: hashed words and word pairs in a fixed-size bag, L2-normalised. Deterministic, no key, no network,
/// so tests and <c>make up</c> retrieve the right passage without any vendor. It knows no synonyms; Voyage does.
/// </summary>
public sealed class HashedEmbedder(int dimensions = 1024) : IEmbedder
{
    public string Model => $"hashed-ngram-{dimensions}";
    public string Provider => "local";
    public string Region => "local";
    public int Dimensions => dimensions;

    public Task<float[][]> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct) => Task.FromResult(texts.Select(Embed).ToArray());

    public float[] Embed(string text)
    {
        var v = new float[dimensions];
        var words = Tokens(text);
        for (var i = 0; i < words.Count; i++)
        {
            Bump(v, words[i], 1f);
            if (i > 0) Bump(v, words[i - 1] + " " + words[i], 0.5f);
        }

        var norm = MathF.Sqrt(v.Sum(x => x * x));
        if (norm > 0) for (var i = 0; i < v.Length; i++) v[i] /= norm;
        return v;
    }

    private void Bump(float[] v, string token, float weight)
    {
        // A stable hash: string.GetHashCode is randomised per process, which would make the index unreadable after a restart.
        var h = 2166136261u;
        foreach (var c in token) h = (h ^ c) * 16777619u;
        v[(int)(h % (uint)dimensions)] += (h & 0x80000000u) == 0 ? weight : -weight;
    }

    // Function words carry no meaning for retrieval and would let a long passage outscore the right short one.
    private static readonly HashSet<string> StopWords = ["a", "an", "the", "is", "are", "and", "or", "of", "to", "in", "on", "at", "by", "for", "with", "as", "it", "its", "that", "this", "than", "be", "so", "not", "no", "only", "within", "rather"];

    public static List<string> Tokens(string text)
    {
        var words = new List<string>();
        var start = -1;
        for (var i = 0; i <= text.Length; i++)
        {
            var inWord = i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '/' || text[i] == '.');
            if (inWord && start < 0) start = i;
            if (!inWord && start >= 0)
            {
                var word = text[start..i].ToLowerInvariant().TrimEnd('.');
                if (!StopWords.Contains(word)) words.Add(word);
                start = -1;
            }
        }

        return words;
    }
}

public sealed class VoyageOptions
{
    public string Model { get; set; } = "voyage-3.5";
    public string BaseUrl { get; set; } = "https://api.voyageai.com/v1/";
    public int Dimensions { get; set; } = 1024;
}

/// <summary>Voyage AI embeddings over HTTPS, used only when a key is configured. Guideline text and loop fields only; processing is in the United States.</summary>
public sealed class VoyageEmbedder(HttpClient http, VoyageOptions options) : IEmbedder
{
    public string Model => options.Model;
    public string Provider => "voyage";
    public string Region => "us";
    public int Dimensions => options.Dimensions;

    public async Task<float[][]> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        using var response = await http.PostAsJsonAsync("embeddings", new { input = texts, model = options.Model, output_dimension = options.Dimensions }, ct);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<VoyageResponse>(ct) ?? throw new InvalidOperationException("Empty embedding response");
        Debug.Assert(body.Data.Length == texts.Count);
        return body.Data.OrderBy(d => d.Index).Select(d => d.Embedding).ToArray();
    }

    private sealed record VoyageResponse([property: JsonPropertyName("data")] VoyageVector[] Data);

    private sealed record VoyageVector([property: JsonPropertyName("index")] int Index, [property: JsonPropertyName("embedding")] float[] Embedding);
}
