using System.Text.RegularExpressions;
using CareLoop.OpenmrsIntegration.Contracts;
using Hl7.Fhir.Model;

namespace CareLoop.OpenmrsIntegration.Infrastructure;

/// <summary>Pure mapping from FHIR R4 resources to the events the loops engine understands. Tested against recorded responses.</summary>
public static partial class FhirMapper
{
    public const string Systolic = "8480-6";
    public const string Diastolic = "8462-4";
    public const string BloodPressurePanel = "85354-9";
    public const string Glucose = "2339-0";
    public const string ViralLoad = "25836-8";
    public const string ReturnVisit = "return-visit";
    /// <summary>SNOMED CT "Patient referral", FHIR's ServiceRequest category for a referral.</summary>
    public const string PatientReferral = "3457005";

    // CIEL concept ids OpenMRS uses when no LOINC mapping is attached: systolic, diastolic, glucose (mg/dL), viral load, return visit date.
    private static readonly Dictionary<string, string> Ciel = new() { ["5085"] = Systolic, ["5086"] = Diastolic, ["887"] = Glucose, ["856"] = ViralLoad, ["5096"] = ReturnVisit, ["1271"] = "1271", ["165300"] = ReturnVisit };

    public static string? CodeOf(CodeableConcept? concept)
    {
        if (concept is null) return null;
        // OpenMRS's own CIEL concept decides first: its LOINC cross-maps name a neighbour of the reading the rules know
        // (2345-7 serum glucose for 887, 35094-2 for the 5086 diastolic), and taking those dropped every one (issue #15).
        foreach (var c in concept.Coding)
        {
            if (c.Code is null) continue;
            if (c.System?.Contains("ciel", StringComparison.OrdinalIgnoreCase) == true && Ciel.TryGetValue(c.Code, out var mapped)) return mapped;
            if (CielUuid().Match(c.Code) is { Success: true } m && Ciel.TryGetValue(m.Groups[1].Value, out var fromUuid)) return fromUuid;
        }

        foreach (var c in concept.Coding)
        {
            if (c.System?.Contains("loinc", StringComparison.OrdinalIgnoreCase) == true && c.Code is not null) return c.Code;
        }

        return concept.Coding.FirstOrDefault()?.Code;
    }

    public static string Ref(ResourceReference? r) => r?.Reference?.Split('/').Last() ?? "";

    public static IEnumerable<object> Map(Observation o)
    {
        var patient = Ref(o.Subject);
        var at = When(o.Effective) ?? When(o.IssuedElement) ?? DateTimeOffset.UtcNow;
        var code = CodeOf(o.Code);
        if (patient.Length == 0 || code is null || o.Status is ObservationStatus.EnteredInError or ObservationStatus.Cancelled) yield break;
        if (code == ReturnVisit)
        {
            if (o.Value is FhirDateTime d && d.TryToDateTimeOffset(out var when)) yield return new ReturnVisitScheduled(patient, $"obs:{o.Id}", DateOnly.FromDateTime(when.Date));
            yield break;
        }

        int? systolic = null, diastolic = null;
        foreach (var comp in o.Component)
        {
            var cc = CodeOf(comp.Code);
            var v = (comp.Value as Quantity)?.Value;
            if (cc == Systolic) systolic = (int?)v;
            if (cc == Diastolic) diastolic = (int?)v;
        }

        if (systolic is not null || diastolic is not null)
        {
            yield return new ObservationRecorded(patient, o.Id!, BloodPressurePanel, null, "mmHg", systolic, diastolic, at, "openmrs");
            yield break;
        }

        if (o.Value is Quantity q && q.Value is { } value)
        {
            var unit = q.Unit ?? q.Code;
            // OpenMRS dictionaries record glucose in mg/dL; the rules work in mmol/L.
            if (code == Glucose && unit?.Contains("mg", StringComparison.OrdinalIgnoreCase) == true) { value = Math.Round(value / 18.016m, 1); unit = "mmol/L"; }
            yield return new ObservationRecorded(patient, o.Id!, code, value, unit, null, null, at, "openmrs");
        }
    }

    public static EncounterRecorded? Map(Encounter e)
    {
        var patient = Ref(e.Subject);
        if (patient.Length == 0 || e.Status is Encounter.EncounterStatus.Cancelled or Encounter.EncounterStatus.EnteredInError) return null;
        var at = When(e.Period?.StartElement) ?? e.Meta?.LastUpdated ?? DateTimeOffset.UtcNow;
        return new EncounterRecorded(patient, e.Id!, e.Type.FirstOrDefault()?.Coding.FirstOrDefault()?.Display ?? e.Type.FirstOrDefault()?.Text ?? "visit", at);
    }

    public static ReferralRecorded? Map(ServiceRequest s)
    {
        var patient = Ref(s.Subject);
        if (patient.Length == 0 || s.Status is RequestStatus.Revoked or RequestStatus.EnteredInError or RequestStatus.Completed) return null;
        // OpenMRS's FHIR2 builds every ServiceRequest from a lab or test order and sets no category (issue #18).
        if (!s.Category.Any(c => c.Coding.Any(k => k.Code == PatientReferral))) return null;
        var at = When(s.AuthoredOnElement) ?? s.Meta?.LastUpdated ?? DateTimeOffset.UtcNow;
        return new ReferralRecorded(patient, s.Id!, CodeOf(s.Code) ?? s.Code?.Text ?? "referral", at);
    }

    public static MedicationRequested? Map(MedicationRequest m)
    {
        var patient = Ref(m.Subject);
        if (patient.Length == 0 || m.Status is not MedicationRequest.MedicationrequestStatus.Active) return null;
        var start = When(m.AuthoredOnElement) ?? m.Meta?.LastUpdated ?? DateTimeOffset.UtcNow;
        var days = m.DispenseRequest?.ExpectedSupplyDuration?.Value is { } d ? (double)d : 30;
        var end = m.DispenseRequest?.ValidityPeriod?.EndElement is { } ve && When(ve) is { } vend ? vend : start.AddDays(days);
        return new MedicationRequested(patient, m.Id!, end);
    }

    public static (PatientRegistered Registered, PatientDeceased? Deceased) Map(Patient p)
    {
        var community = p.Identifier.FirstOrDefault(i => (i.System ?? "").Contains("cht", StringComparison.OrdinalIgnoreCase) || (i.Type?.Text ?? "").Contains("community", StringComparison.OrdinalIgnoreCase) || (i.Type?.Coding.FirstOrDefault()?.Display ?? "").Contains("community", StringComparison.OrdinalIgnoreCase))?.Value;
        var deceased = p.Deceased switch
        {
            FhirBoolean { Value: true } => new PatientDeceased(p.Id!, p.Meta?.LastUpdated ?? DateTimeOffset.UtcNow),
            FhirDateTime d when d.TryToDateTimeOffset(out var at) => new PatientDeceased(p.Id!, at),
            _ => null,
        };
        return (new PatientRegistered(p.Id!, community), deceased);
    }

    public static DateTimeOffset? When(DataType? element) => element switch
    {
        FhirDateTime d when d.TryToDateTimeOffset(out var at) => at,
        Instant { Value: { } i } => i,
        Period per => When(per.StartElement),
        _ => null,
    };

    [GeneratedRegex("^(\\d+)A{20,}$")]
    private static partial Regex CielUuid();
}
