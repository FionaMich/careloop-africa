using CareLoop.Markets;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CareLoop.PatientApi.Domain;
using CareLoop.PatientApi.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace CareLoop.PatientApi.Tests;

[Collection(IntegrationCollection.Name)]
public sealed class DeviceBindingTests(IntegrationFixture fixture)
{
    [Fact, Trait("Category", "EdgeCase"), Trait("Category", "Regression")]
    public async Task EC_APP_005_a_second_phone_binds_as_pending_until_the_first_phone_confirms_it()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = fixture.App.CreateClient();
        var phone = SyntheticPhone();
        var patientRef = $"binding-{Guid.NewGuid():N}";

        var first = await VerifyAsync(client, phone, patientRef, "first phone", ct);
        Assert.Equal("Active", first.GetProperty("status").GetString());

        var second = await VerifyAsync(client, phone, patientRef, "new SIM", ct);
        Assert.Equal("PendingConfirmation", second.GetProperty("status").GetString());

        var sync = await client.PostAsJsonAsync("/v1/sync", new { events = Array.Empty<object>(), since = (string?)null }, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, sync.StatusCode); // no token at all

        client.DefaultRequestHeaders.Authorization = new("Bearer", first.GetProperty("token").GetString());
        var confirm = await client.PostAsync($"/v1/me/devices/{second.GetProperty("deviceId").GetGuid()}/confirm", null, ct);
        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);

        var devices = await client.GetFromJsonAsync<JsonElement>("/v1/me/devices", ct);
        Assert.All(devices.EnumerateArray(), d => Assert.Equal("Active", d.GetProperty("status").GetString()));
    }

    [Fact, Trait("Category", "EdgeCase"), Trait("Category", "Regression")]
    public async Task EC_APP_006_a_helper_phone_loses_access_at_its_end_date_and_is_told_to_wipe()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = fixture.App.CreateClient();
        var phone = SyntheticPhone();
        var patientRef = $"helper-{Guid.NewGuid():N}";
        var helper = await VerifyAsync(client, phone, patientRef, "mother's phone", ct);
        var deviceId = helper.GetProperty("deviceId").GetGuid();

        var inThePast = await client.PostAsJsonAsync($"/v1/patients/{patientRef}/devices/{deviceId}/helper", new { accessEndsAt = DateTimeOffset.UtcNow.AddMinutes(-1) }, ct);
        Assert.Equal(HttpStatusCode.Conflict, inThePast.StatusCode);

        var marked = await client.PostAsJsonAsync($"/v1/patients/{patientRef}/devices/{deviceId}/helper", new { accessEndsAt = DateTimeOffset.UtcNow.AddSeconds(2) }, ct);
        Assert.Equal(HttpStatusCode.NoContent, marked.StatusCode);

        client.DefaultRequestHeaders.Authorization = new("Bearer", helper.GetProperty("token").GetString());
        var before = await client.PostAsJsonAsync("/v1/sync", new { events = Array.Empty<object>(), since = (string?)null }, ct);
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        await Task.Delay(TimeSpan.FromSeconds(2.5), ct);
        var after = await client.PostAsJsonAsync("/v1/sync", new { events = Array.Empty<object>(), since = (string?)null }, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
        Assert.True((await after.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("wipe").GetBoolean());
    }

    /// <summary>Plants a sign-in code the way /auth/start would after messaging delivered it, then verifies it.</summary>
    private async Task<JsonElement> VerifyAsync(HttpClient client, string phone, string patientRef, string label, CancellationToken ct)
    {
        const string code = "246810";
        using (var scope = fixture.App.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PatientApiDb>();
            var sessions = scope.ServiceProvider.GetRequiredService<Sessions>();
            var hash = sessions.Hash(phone);
            var row = await db.SignInCodes.FindAsync([hash], ct);
            if (row is null) db.SignInCodes.Add(row = new SignInCode { PhoneHash = hash, CodeHash = "", PatientRef = patientRef });
            row.CodeHash = sessions.Hash(code);
            row.PatientRef = patientRef;
            row.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(10);
            row.Attempts = 0;
            await db.SaveChangesAsync(ct);
        }

        var reply = await client.PostAsJsonAsync("/v1/auth/verify", new { phone, code, deviceLabel = label }, ct);
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        return await reply.Content.ReadFromJsonAsync<JsonElement>(ct);
    }

    /// <summary>A synthetic mobile number in the current pack's national format, in E.164, so the suite runs for every country.</summary>
    private static string SyntheticPhone()
    {
        var rules = MarketPack.Current().Phone;
        return rules.ToE164(rules.TrunkPrefix + rules.MobilePrefixes.Split('|')[0] + Random.Shared.Next(600, 999).ToString().PadLeft(rules.NationalLength - 1, '0'))!;
    }
}
