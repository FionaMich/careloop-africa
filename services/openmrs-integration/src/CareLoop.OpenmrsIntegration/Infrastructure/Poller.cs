using CareLoop.OpenmrsIntegration.Contracts;
using CareLoop.OpenmrsIntegration.Domain;
using Hl7.Fhir.Model;
using Task = System.Threading.Tasks.Task;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wolverine.EntityFrameworkCore;

namespace CareLoop.OpenmrsIntegration.Infrastructure;

public sealed record PollReport(int Read, int Published, IReadOnlyDictionary<string, string?> Errors, bool More);

public sealed record ReplayReport(int Read, int Published, int Unchanged, IReadOnlyList<string> Missing);

/// <summary>
/// One pass: for each resource type, read what changed since the cursor, read each candidate back by id, turn new
/// versions into events, and advance the cursor only when the type succeeded. Events and cursor commit together.
/// </summary>
public sealed class PollPass(OpenmrsClient client, IDbContextOutbox<OpenmrsIntegrationDb> outbox, TimeProvider clock, ILogger<PollPass> logger)
{
    public static readonly string[] Types = ["Patient", "Observation", "Encounter", "ServiceRequest", "MedicationRequest"];

    private OpenmrsIntegrationDb Db => outbox.DbContext;

    public async Task<PollReport> RunAsync(CancellationToken ct)
    {
        int read = 0, published = 0;
        var more = false;
        var errors = new Dictionary<string, string?>();
        foreach (var type in Types)
        {
            var cursor = await Db.Cursors.FindAsync([type], ct);
            if (cursor is null)
            {
                cursor = new PollCursor { ResourceType = type, LastUpdated = DateTimeOffset.UnixEpoch };
                Db.Cursors.Add(cursor);
            }

            try
            {
                var (changed, typeHasMore) = await client.ChangedSinceAsync(type, cursor.LastUpdated, ct);
                more |= typeHasMore;
                read += changed.Count;
                var newest = cursor.LastUpdated;
                foreach (var listed in changed.Where(r => r.Id is not null))
                {
                    var fresh = await ReadBackAsync(listed, ct) ?? listed;
                    var version = fresh.Meta?.VersionId ?? fresh.Meta?.LastUpdated?.ToString("o") ?? "1";
                    var seen = await Db.Seen.FindAsync([type, fresh.Id!], ct);
                    if (seen?.VersionId == version) continue;
                    foreach (var e in await EventsFor(fresh, ct))
                    {
                        await outbox.PublishAsync(e);
                        published++;
                    }

                    if (seen is null) Db.Seen.Add(new SeenResource { ResourceType = type, Id = fresh.Id!, VersionId = version, SeenAt = clock.GetUtcNow() });
                    else { seen.VersionId = version; seen.SeenAt = clock.GetUtcNow(); }
                    if (fresh.Meta?.LastUpdated is { } lu && lu > newest) newest = lu;
                }

                cursor.LastUpdated = newest;
                cursor.LastSuccessAt = clock.GetUtcNow();
                cursor.LastError = null;
                errors[type] = null;
            }
            catch (OpenmrsUnavailableException e)
            {
                // The cursor stays put: the next pass resumes from the same point (EC-OPS-02).
                cursor.LastError = e.Message;
                errors[type] = e.Message;
                logger.LogWarning("OpenMRS poll of {ResourceType} failed: {Reason}; cursor kept", type, e.Message);
            }
        }

        // Once per pass: a Wolverine outbox sends what it holds at its first flush and only stores what comes after, so
        // a flush per type left every event after the first type in the outbox table, never sent (issue #14).
        await outbox.SaveChangesAndFlushMessagesAsync(ct);
        return new PollReport(read, published, errors, more);
    }

    /// <summary>Issue #24: read observations again from OpenMRS and publish what today's mapper makes of them. A stored row
    /// that already matches today's mapping publishes nothing, so a second replay changes nothing.</summary>
    public async Task<ReplayReport> ReplayObservationsAsync(IReadOnlyCollection<string> ids, CancellationToken ct)
    {
        int read = 0, published = 0, unchanged = 0;
        var missing = new List<string>();
        foreach (var id in ids.Distinct())
        {
            if (await client.ReadAsync<Observation>(id, ct) is not { } o)
            {
                missing.Add(id);
                continue;
            }

            read++;
            foreach (var e in FhirMapper.Map(o))
            {
                if (e is ObservationRecorded r && !await RememberAsync(r, ct))
                {
                    unchanged++;
                    continue;
                }

                await outbox.PublishAsync(e);
                published++;
            }
        }

        await outbox.SaveChangesAndFlushMessagesAsync(ct);
        return new ReplayReport(read, published, unchanged, missing);
    }

    /// <summary>Keeps the summary row in step with today's mapping; false when it already matched.</summary>
    private async Task<bool> RememberAsync(ObservationRecorded obs, CancellationToken ct)
    {
        var row = await Db.Observations.FindAsync([obs.ObservationRef], ct);
        if (row is null)
        {
            Db.Observations.Add(new ObservationSummary { ObservationRef = obs.ObservationRef, PatientRef = obs.PatientRef, Code = obs.Code, Value = obs.Value, Unit = obs.Unit, Systolic = obs.Systolic, Diastolic = obs.Diastolic, EffectiveAt = obs.EffectiveAt });
            return true;
        }

        if (row.Code == obs.Code && row.Value == obs.Value && row.Unit == obs.Unit && row.Systolic == obs.Systolic && row.Diastolic == obs.Diastolic && row.EffectiveAt == obs.EffectiveAt) return false;
        (row.Code, row.Value, row.Unit, row.Systolic, row.Diastolic, row.EffectiveAt) = (obs.Code, obs.Value, obs.Unit, obs.Systolic, obs.Diastolic, obs.EffectiveAt);
        return true;
    }

    private async Task<Resource?> ReadBackAsync(Resource listed, CancellationToken ct) => listed switch
    {
        Observation => await client.ReadAsync<Observation>(listed.Id!, ct),
        Encounter => await client.ReadAsync<Encounter>(listed.Id!, ct),
        ServiceRequest => await client.ReadAsync<ServiceRequest>(listed.Id!, ct),
        MedicationRequest => await client.ReadAsync<MedicationRequest>(listed.Id!, ct),
        Patient => await client.ReadAsync<Patient>(listed.Id!, ct),
        _ => null,
    };

    private async Task<List<object>> EventsFor(Resource r, CancellationToken ct)
    {
        var events = new List<object>();
        switch (r)
        {
            case Observation o:
                foreach (var e in FhirMapper.Map(o))
                {
                    events.Add(e);
                    if (e is ObservationRecorded obs) await RememberAsync(obs, ct);
                }
                break;
            case Encounter enc when FhirMapper.Map(enc) is { } e:
                events.Add(e);
                var p = await PatientAsync(e.PatientRef, ct);
                if (p.LastEncounterAt is null || p.LastEncounterAt < e.At) p.LastEncounterAt = e.At;
                break;
            case ServiceRequest s when FhirMapper.Map(s) is { } e:
                events.Add(e);
                if (await Db.Referrals.FindAsync([e.ReferralRef], ct) is null) Db.Referrals.Add(new ReferralSummary { ReferralRef = e.ReferralRef, PatientRef = e.PatientRef, ReasonCode = e.ReasonCode, At = e.At });
                break;
            case ServiceRequest done when done.Status is RequestStatus.Completed or RequestStatus.Revoked:
                if (await Db.Referrals.FindAsync([done.Id!], ct) is { } row) row.Status = done.Status.ToString()!.ToLowerInvariant();
                break;
            case MedicationRequest m when FhirMapper.Map(m) is { } e:
                events.Add(e);
                break;
            case Patient pt:
                var (registered, deceased) = FhirMapper.Map(pt);
                var summary = await PatientAsync(pt.Id!, ct);
                var wasDeceased = summary.Deceased;
                summary.Sex = pt.Gender?.ToString();
                summary.BirthYear = int.TryParse(pt.BirthDate?[..Math.Min(4, pt.BirthDate.Length)], out var y) ? y : null;
                summary.CommunityRef = registered.CommunityRef;
                summary.Deceased = deceased is not null;
                events.Add(registered);
                if (deceased is not null && !wasDeceased) events.Add(deceased);
                break;
        }

        return events;
    }

    private async Task<PatientSummary> PatientAsync(string patientRef, CancellationToken ct)
    {
        var p = await Db.Patients.FindAsync([patientRef], ct);
        if (p is null)
        {
            p = new PatientSummary { PatientRef = patientRef };
            Db.Patients.Add(p);
        }

        p.UpdatedAt = clock.GetUtcNow();
        return p;
    }
}

public sealed class Poller(IServiceProvider services, OpenmrsOptions options, ILogger<Poller> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.PollingEnabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(5, options.PollEverySeconds)));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                // A pass is capped and commits on its own; while one was capped the next starts at once (issue #17).
                PollReport report;
                do
                {
                    await using var scope = services.CreateAsyncScope();
                    report = await scope.ServiceProvider.GetRequiredService<PollPass>().RunAsync(stoppingToken);
                    if (report.Published > 0) logger.LogInformation("Poll published {Published} events from {Read} resources", report.Published, report.Read);
                }
                while (report.More);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Poll pass failed; the next tick retries");
            }
        }
    }
}
