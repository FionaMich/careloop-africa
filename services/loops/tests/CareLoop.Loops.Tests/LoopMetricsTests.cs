using System.Diagnostics.Metrics;
using CareLoop.Loops.Domain;

namespace CareLoop.Loops.Tests;

/// <summary>What the loop engine tells Prometheus and Grafana: counts and hours by type and country, never a patient.</summary>
public sealed class LoopMetricsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 9, 0, 0, TimeSpan.FromHours(3));

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_OPS_07_a_loop_through_its_whole_life_reports_counts_and_hours_but_never_a_patient_or_a_reading()
    {
        var seen = new List<(string Instrument, double Value, Dictionary<string, string?> Tags)>();
        var me = Environment.CurrentManagedThreadId; // the meter is static: other tests running in parallel record on their own threads
        using var listener = new MeterListener();
        listener.InstrumentPublished = (i, l) => { if (i.Meter.Name == "CareLoop.Loops") l.EnableMeasurementEvents(i); };
        listener.SetMeasurementEventCallback<long>((i, v, tags, _) => { if (Environment.CurrentManagedThreadId == me) seen.Add((i.Name, v, Collect(tags))); });
        listener.SetMeasurementEventCallback<double>((i, v, tags, _) => { if (Environment.CurrentManagedThreadId == me) seen.Add((i.Name, v, Collect(tags))); });
        listener.Start();

        var loop = Loop.Open("KE-CANARY-777", null, LoopType.RedFlagBp, "bp-severe", "182/112", "obs:canary", OwnerRole.Clinician, Now, TimeSpan.FromHours(4), TimeSpan.FromDays(1), TimeSpan.FromDays(7), "ke", Now);
        loop.MarkContacted("sms", Now.AddHours(3));
        loop.Escalate(OwnerRole.Nurse, TimeSpan.FromDays(1), Now.AddDays(2), "no evidence");
        loop.Close(CloseReason.Seen, "enc:canary", Now.AddDays(3), "nurse");

        var mine = seen.Where(s => s.Tags.GetValueOrDefault("type") == "RedFlagBp").ToList();
        Assert.Equal(["careloop.loops.opened", "careloop.loops.first_contact", "careloop.loops.escalated", "careloop.loops.closed"], mine.Select(s => s.Instrument));
        Assert.Equal(3, mine.Single(s => s.Instrument == "careloop.loops.first_contact").Value);
        Assert.Equal("Seen", mine.Last().Tags["reason"]);
        foreach (var value in mine.SelectMany(s => s.Tags.Values))
        {
            Assert.DoesNotContain("CANARY", value ?? "", StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("182", value ?? "");
            Assert.DoesNotContain("canary", value ?? "");
        }
    }

    private static Dictionary<string, string?> Collect(ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var d = new Dictionary<string, string?>();
        foreach (var t in tags) d[t.Key] = t.Value?.ToString();
        return d;
    }
}
