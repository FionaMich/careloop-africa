using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CareLoop.Loops.Knowledge;

/// <summary>One passage of a country's guideline notes: the unit that is embedded, stored and cited as [G1].</summary>
public sealed record GuidelinePassage(string Id, string Market, string Title, string Text, string Source, string Keywords = "");

public sealed record GuidelineHit(GuidelinePassage Passage, float Score);

/// <summary>Where vectors live. Qdrant in Compose; memory in unit tests. Payloads hold guideline text only, never patient data.</summary>
public interface IVectorIndex
{
    string Kind { get; }
    Task EnsureCollectionAsync(string collection, int dimensions, CancellationToken ct);
    Task UpsertAsync(string collection, IReadOnlyList<(GuidelinePassage Passage, float[] Vector)> points, CancellationToken ct);
    Task<IReadOnlyList<GuidelineHit>> SearchAsync(string collection, float[] vector, int limit, CancellationToken ct);
    Task<long> CountAsync(string collection, CancellationToken ct);
}

public sealed class InMemoryIndex : IVectorIndex
{
    private readonly Dictionary<string, Dictionary<string, (GuidelinePassage Passage, float[] Vector)>> collections = new();

    public string Kind => "memory";

    public Task EnsureCollectionAsync(string collection, int dimensions, CancellationToken ct)
    {
        collections.TryAdd(collection, new());
        return Task.CompletedTask;
    }

    public Task UpsertAsync(string collection, IReadOnlyList<(GuidelinePassage Passage, float[] Vector)> points, CancellationToken ct)
    {
        foreach (var p in points) collections[collection][p.Passage.Id] = p;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<GuidelineHit>> SearchAsync(string collection, float[] vector, int limit, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<GuidelineHit>>(collections[collection].Values.Select(p => new GuidelineHit(p.Passage, Cosine(p.Vector, vector))).OrderByDescending(h => h.Score).Take(limit).ToList());

    public Task<long> CountAsync(string collection, CancellationToken ct) => Task.FromResult((long)collections[collection].Count);

    public static float Cosine(float[] a, float[] b)
    {
        float dot = 0, na = 0, nb = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            na += a[i] * a[i];
            nb += b[i] * b[i];
        }

        return na == 0 || nb == 0 ? 0 : dot / MathF.Sqrt(na * nb);
    }
}

/// <summary>Qdrant through its REST API: one collection per market, cosine distance, the passage as payload. No client package, three endpoints.</summary>
public sealed class QdrantIndex(HttpClient http) : IVectorIndex
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string Kind => "qdrant";

    public async Task EnsureCollectionAsync(string collection, int dimensions, CancellationToken ct)
    {
        using var existing = await http.GetAsync($"collections/{collection}", ct);
        if (existing.IsSuccessStatusCode) return;
        using var created = await http.PutAsJsonAsync($"collections/{collection}", new { vectors = new { size = dimensions, distance = "Cosine" } }, Json, ct);
        created.EnsureSuccessStatusCode();
    }

    public async Task UpsertAsync(string collection, IReadOnlyList<(GuidelinePassage Passage, float[] Vector)> points, CancellationToken ct)
    {
        // A stable UUID per passage makes a re-index an update, not a duplicate (EC-AI-04).
        var body = new { points = points.Select(p => new { id = PointId(p.Passage), vector = p.Vector, payload = p.Passage }).ToArray() };
        using var response = await http.PutAsJsonAsync($"collections/{collection}/points?wait=true", body, Json, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task<IReadOnlyList<GuidelineHit>> SearchAsync(string collection, float[] vector, int limit, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync($"collections/{collection}/points/search", new { vector, limit, with_payload = true }, Json, ct);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<SearchResponse>(Json, ct) ?? throw new InvalidOperationException("Empty search response");
        return result.Result.Select(r => new GuidelineHit(r.Payload, r.Score)).ToList();
    }

    public async Task<long> CountAsync(string collection, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync($"collections/{collection}/points/count", new { exact = true }, Json, ct);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<CountResponse>(Json, ct);
        return result?.Result.Count ?? 0;
    }

    public static Guid PointId(GuidelinePassage p) => new(MD5.HashData(Encoding.UTF8.GetBytes($"{p.Market}:{p.Id}")));

    private sealed record SearchResponse([property: JsonPropertyName("result")] SearchPoint[] Result);

    private sealed record SearchPoint([property: JsonPropertyName("score")] float Score, [property: JsonPropertyName("payload")] GuidelinePassage Payload);

    private sealed record CountResponse([property: JsonPropertyName("result")] CountResult Result);

    private sealed record CountResult([property: JsonPropertyName("count")] long Count);
}
