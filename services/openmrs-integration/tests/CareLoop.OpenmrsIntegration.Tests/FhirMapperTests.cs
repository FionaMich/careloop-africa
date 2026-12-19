using CareLoop.OpenmrsIntegration.Contracts;
using CareLoop.OpenmrsIntegration.Infrastructure;
using Hl7.Fhir.Model;
using Hl7.Fhir.Serialization;

namespace CareLoop.OpenmrsIntegration.Tests;

/// <summary>Observations exactly as the local OpenMRS 3 FHIR2 module returned them on 19 December 2026 (synthetic patients).</summary>
public sealed class FhirMapperTests
{
    private static ObservationRecorded Recorded(string name)
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Recorded", $"observation-{name}.json"));
        var observation = new FhirJsonDeserializer().Deserialize<Observation>(json);
        return Assert.IsType<ObservationRecorded>(Assert.Single(FhirMapper.Map(observation)));
    }

    [Fact]
    [Trait("Category", "Regression")]
    public void A_glucose_from_OpenMRS_reaches_the_rules_as_blood_glucose_in_mmol_per_litre()
    {
        // CIEL 887 carries LOINC 2345-7 (serum glucose) in OpenMRS; the rules know the reading as 2339-0 (issue #15).
        var glucose = Recorded("glucose");

        Assert.Equal(FhirMapper.Glucose, glucose.Code);
        Assert.Equal("mmol/L", glucose.Unit);
        Assert.Equal(Math.Round(94m / 18.016m, 1), glucose.Value);
    }

    [Fact]
    [Trait("Category", "Regression")]
    public void A_diastolic_from_OpenMRS_reaches_the_rules_as_a_diastolic_pressure()
    {
        // CIEL 5086 carries LOINC 35094-2 in OpenMRS; the rules know the diastolic as 8462-4 (issue #15).
        Assert.Equal(FhirMapper.Diastolic, Recorded("diastolic").Code);
    }

    [Fact]
    public void A_systolic_and_a_viral_load_from_OpenMRS_keep_their_rule_codes()
    {
        Assert.Equal(FhirMapper.Systolic, Recorded("systolic").Code);
        var viralLoad = Recorded("viral-load");
        Assert.Equal(FhirMapper.ViralLoad, viralLoad.Code);
        Assert.Equal(4931m, viralLoad.Value);
    }

    [Fact]
    [Trait("Category", "Regression")]
    public void An_OpenMRS_lab_order_is_not_a_community_referral()
    {
        // FHIR2 builds every ServiceRequest from a TestOrder and sets no category, so each lab order opened a referral loop
        // and a community task (issue #18).
        Assert.Null(FhirMapper.Map(LabOrder()));
    }

    [Fact]
    public void A_service_request_in_the_patient_referral_category_is_a_referral()
    {
        var request = LabOrder();
        request.Category.Add(new CodeableConcept("http://snomed.info/sct", FhirMapper.PatientReferral));

        var referral = Assert.IsType<ReferralRecorded>(FhirMapper.Map(request));
        Assert.Equal("1d14ac67-a482-413b-bb6f-5e3304a06262", referral.ReferralRef);
    }

    private static ServiceRequest LabOrder() =>
        new FhirJsonDeserializer().Deserialize<ServiceRequest>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Recorded", "servicerequest-lab-order.json")));
}
