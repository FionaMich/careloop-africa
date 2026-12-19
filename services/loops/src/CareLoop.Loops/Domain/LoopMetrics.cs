using System.Diagnostics.Metrics;

namespace CareLoop.Loops.Domain;

/// <summary>
/// Counts per loop type and country, never per patient: labels are enums and a country code, so a Prometheus series
/// can never carry a patient reference (EC-OPS-07). Counted where the state changes, before the save; a save that
/// fails and is retried by Wolverine counts twice. shortcut: counts at-least-once, move to the outbox's LoopOpened and
/// LoopClosed events if a dashboard ever needs exact numbers.
/// </summary>
public static class LoopMetrics
{
    private static readonly Meter Meter = new("CareLoop.Loops");
    private static readonly Counter<long> Opened = Meter.CreateCounter<long>("careloop.loops.opened", "{loop}", "Loops opened by the clinician rules");
    private static readonly Counter<long> Escalated = Meter.CreateCounter<long>("careloop.loops.escalated", "{loop}", "Loops whose deadline passed with no evidence");
    private static readonly Counter<long> Closed = Meter.CreateCounter<long>("careloop.loops.closed", "{loop}", "Loops closed, by reason");
    private static readonly Counter<long> OutsideWindow = Meter.CreateCounter<long>("careloop.loops.outside_window", "{reading}", "Readings too old on first read to open a loop (issue #23)");
    private static readonly Histogram<double> FirstContact = Meter.CreateHistogram<double>("careloop.loops.first_contact", "h", "Hours from the record in OpenMRS to the first contact attempt",
        advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = [1, 4, 12, 24, 48, 72, 168] });

    public static void RecordOpened(Loop l) => Opened.Add(1, Tags(l));
    public static void RecordEscalated(Loop l, OwnerRole to) => Escalated.Add(1, [.. Tags(l), new("to", to.ToString())]);
    public static void RecordClosed(Loop l, CloseReason reason) => Closed.Add(1, [.. Tags(l), new("reason", reason.ToString())]);
    public static void RecordOutsideWindow(LoopType type, string market) => OutsideWindow.Add(1, [new("type", type.ToString()), new("market", market)]);
    public static void RecordFirstContact(Loop l, DateTimeOffset now) => FirstContact.Record(Math.Max(0, (now - l.OpenedAt).TotalHours), Tags(l));

    private static KeyValuePair<string, object?>[] Tags(Loop l) => [new("type", l.Type.ToString()), new("market", l.Market)];
}
