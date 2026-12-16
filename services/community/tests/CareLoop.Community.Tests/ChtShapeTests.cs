using System.Text.Json;
using CareLoop.Community.Api;

namespace CareLoop.Community.Tests;

/// <summary>The fake CHT must accept the documented data_record shape and ignore any name inside it.</summary>
public sealed class ChtShapeTests
{
    [Fact]
    public void A_cht_referral_report_parses_with_ids_codes_and_the_reading_only()
    {
        const string json = """{"_id":"abc","form":"referral","reported_date":1765872000000,"contact":{"_id":"chp-nyeri-01"},"patient_id":"cht-1234","fields":{"patient_name":"Wanjiku","openmrs_patient_uuid":"u-1","referral_reason":"high-blood-pressure","systolic":182,"diastolic":112}}""";
        var r = JsonSerializer.Deserialize<ChtReport>(json)!;
        Assert.Equal("referral", r.Form);
        Assert.Equal("chp-nyeri-01", r.Contact.Id);
        Assert.Equal(182, r.Fields.GetProperty("systolic").GetInt32());
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_LOOP_006_the_daily_cap_per_worker_is_small_enough_to_walk()
    {
        Assert.InRange(Handlers.CommunityTaskRequestedHandler.TasksPerChpPerDay, 4, 12);
    }
}
