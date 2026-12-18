using CareLoop.Loops.Knowledge;
using CareLoop.Loops.Summary;
using CareLoop.Markets;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace CareLoop.Loops.Tests;

/// <summary>Retrieval without Docker: the local embedder, the memory index and the guard's guideline tokens.</summary>
public sealed class GuidelineRetrievalTests
{
    private static readonly MarketPack Ke = MarketPack.Load("ke");

    private static GuidelineRetriever Retriever() => new(new HashedEmbedder(), new InMemoryIndex(), Ke);

    private static readonly SummaryInput Input = new(
        [
            new SummaryInputLoop("L1", Guid.NewGuid(), "red-flag-bp", "bp-severe", "182/112", new(2026, 12, 16), new(2026, 12, 17), "Clinician", "Open"),
            new SummaryInputLoop("L2", Guid.NewGuid(), "high-viral-load", "vl-high", "12000", new(2026, 12, 13), new(2026, 12, 27), "Nurse", "Open"),
        ],
        [new SummaryPassage("G1", "severe-blood-pressure-reading", "Severe blood pressure reading", "A reading at or above 180/110 mmHg is a red flag.", "national hypertension guideline")]);

    [Fact]
    public void Every_market_ships_guideline_notes_with_a_source_on_each_passage()
    {
        foreach (var code in MarketPack.Codes())
        {
            var passages = GuidelineStore.Load(MarketPack.Load(code));
            Assert.True(passages.Count >= 8, code);
            Assert.All(passages, p => Assert.False(string.IsNullOrWhiteSpace(p.Source), $"{code}:{p.Id} has no source"));
        }
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_001_the_local_embedder_is_deterministic_and_unit_length_so_the_index_survives_a_restart()
    {
        var a = new HashedEmbedder().Embed("blood pressure 182/112 red flag");
        var b = new HashedEmbedder().Embed("blood pressure 182/112 red flag");
        Assert.Equal(a, b);
        Assert.InRange(MathF.Sqrt(a.Sum(x => x * x)), 0.999f, 1.001f);
        Assert.NotEqual(a, new HashedEmbedder().Embed("viral load 12000"));
    }

    [Fact]
    public async Task The_passage_behind_each_seeded_loop_is_the_top_hit()
    {
        var r = Retriever();
        await r.IndexAsync(GuidelineStore.Load(Ke), TestContext.Current.CancellationToken);
        Assert.Equal("severe-blood-pressure-reading", (await r.SearchAsync(GuidelineRetriever.Query(Input.Loops[0]), 1, TestContext.Current.CancellationToken))[0].Passage.Id);
        Assert.Equal("high-hiv-viral-load", (await r.SearchAsync(GuidelineRetriever.Query(Input.Loops[1]), 1, TestContext.Current.CancellationToken))[0].Passage.Id);
        Assert.Equal("community-referral-not-completed", (await r.SearchAsync("community referral community referral", 1, TestContext.Current.CancellationToken))[0].Passage.Id);
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_002_a_line_may_cite_a_retrieved_passage_but_a_line_citing_an_unknown_passage_is_dropped()
    {
        var (lines, dropped) = LoopSummaryGuard.Filter("A severe reading of 182/112 is a red flag [L1][G1]. The viral load of 12000 is above the threshold [L2][G7]. Nobody has called yet [L2].", Input);
        Assert.Equal(2, lines.Count);
        Assert.Equal(1, dropped);
        Assert.Equal(["G1"], lines[0].Guidelines);
        Assert.Null(lines[1].Guidelines);
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_003_what_is_embedded_for_a_loop_is_its_type_reason_and_value_and_nothing_from_the_record()
    {
        var loop = new SummaryInputLoop("L1", Guid.NewGuid(), "high-viral-load", "vl-high", "12000", new(2026, 12, 13), new(2026, 12, 27), "Nurse", "Open");
        Assert.Equal("high viral load viral load high 12000", GuidelineRetriever.Query(loop));
        var prompt = LoopSummaryGuard.UserMessage(Input);
        Assert.Contains("[G1] Severe blood pressure reading", prompt);
        Assert.DoesNotContain("KE-", prompt);
    }

    [Fact]
    public async Task Passages_for_a_summary_are_one_per_loop_deduplicated_and_tokenised_in_order()
    {
        var r = Retriever();
        await r.IndexAsync(GuidelineStore.Load(Ke), TestContext.Current.CancellationToken);
        var twoBpLoops = new List<SummaryInputLoop> { Input.Loops[0], Input.Loops[0] with { Token = "L2" }, Input.Loops[1] with { Token = "L3" } };
        var passages = await r.ForLoopsAsync(twoBpLoops, 0.15f, TestContext.Current.CancellationToken);
        Assert.Equal(["G1", "G2"], passages.Select(p => p.Token));
        Assert.Equal(["severe-blood-pressure-reading", "high-hiv-viral-load"], passages.Select(p => p.PassageId));
    }
}

/// <summary>The same retriever against a real Qdrant in Docker: the collection, a stable point per passage, and search through its REST API.</summary>
public sealed class QdrantIndexTests : IAsyncLifetime
{
    private readonly IContainer qdrant = new ContainerBuilder("qdrant/qdrant:v1.12.4").WithPortBinding(6333, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(6333).ForPath("/readyz"))).Build();

    private HttpClient http = null!;

    public async ValueTask InitializeAsync()
    {
        Environment.SetEnvironmentVariable("TESTCONTAINERS_RYUK_DISABLED", "true");
        await qdrant.StartAsync();
        http = new HttpClient { BaseAddress = new Uri($"http://{qdrant.Hostname}:{qdrant.GetMappedPublicPort(6333)}/") };
    }

    public async ValueTask DisposeAsync()
    {
        http.Dispose();
        await qdrant.DisposeAsync();
    }

    [Fact, Trait("Category", "EdgeCase")]
    public async Task EC_AI_004_indexing_twice_leaves_one_point_per_passage_and_the_right_passage_still_ranks_first()
    {
        var pack = MarketPack.Load("ke");
        var r = new GuidelineRetriever(new HashedEmbedder(), new QdrantIndex(http), pack);
        var passages = GuidelineStore.Load(pack);
        await r.IndexAsync(passages, TestContext.Current.CancellationToken);
        await r.IndexAsync(passages, TestContext.Current.CancellationToken);
        Assert.Equal(passages.Count, await r.Index.CountAsync(r.Collection, TestContext.Current.CancellationToken));
        var hits = await r.SearchAsync("red flag blood pressure severe 182/112", 3, TestContext.Current.CancellationToken);
        Assert.Equal("severe-blood-pressure-reading", hits[0].Passage.Id);
        Assert.All(hits, h => Assert.DoesNotContain("KE-", h.Passage.Text));
    }
}
