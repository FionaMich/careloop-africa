using System.Net;
using System.Net.Http.Json;
using CareLoop.Loops.Api;
using CareLoop.Loops.Domain;
using CareLoop.Loops.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace CareLoop.Loops.Tests;

/// <summary>The same service with its vector index pointed at a closed port: the summary must still come back (EC-AI-05).</summary>
[Collection(IntegrationCollection.Name)]
public sealed class SummaryWithoutIndexTests(IntegrationFixture fixture)
{
    [Fact, Trait("Category", "EdgeCase")]
    public async Task EC_AI_005_with_qdrant_down_the_summary_is_served_without_citations_and_the_worklist_is_untouched()
    {
        var ct = TestContext.Current.CancellationToken;
        var patientRef = $"KE-TST-{Guid.NewGuid():N}"[..14];
        using var noIndex = fixture.App.WithWebHostBuilder(web => web.UseSetting("Knowledge:QdrantUrl", "http://127.0.0.1:9/"));
        await using (var scope = noIndex.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LoopsDb>();
            var now = DateTimeOffset.UtcNow;
            db.Loops.Add(Loop.Open(patientRef, null, LoopType.RedFlagBp, "bp-severe", "182/112", "obs-test", OwnerRole.Clinician, now, TimeSpan.FromHours(4), TimeSpan.FromHours(24), TimeSpan.FromDays(7), "ke", now));
            await db.SaveChangesAsync(ct);
        }

        using var client = noIndex.CreateClient();
        var response = await client.PostAsync($"/v1/patients/{patientRef}/summary", null, ct);
        var worklist = await client.GetAsync("/v1/worklist", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var summary = await response.Content.ReadFromJsonAsync<SummaryView>(ct);
        Assert.Equal("Fallback", summary!.Status);
        Assert.NotEmpty(summary.Lines);
        Assert.Empty(summary.Passages);
        Assert.Equal(HttpStatusCode.OK, worklist.StatusCode);
        Assert.Contains(fixture.ExportedLogs, line => line.Contains("Guideline retrieval unavailable"));
    }
}
