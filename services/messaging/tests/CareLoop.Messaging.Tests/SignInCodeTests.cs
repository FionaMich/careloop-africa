using CareLoop.Markets;
using System.Net;
using System.Net.Http.Json;
using CareLoop.Messaging.Api;

namespace CareLoop.Messaging.Tests;

[Collection(IntegrationCollection.Name)]
public sealed class SignInCodeTests(IntegrationFixture fixture)
{
    [Fact, Trait("Category", "EdgeCase")]
    public async Task EC_MSG_008_the_sixth_sign_in_code_in_an_hour_for_one_number_is_refused()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = fixture.App.CreateClient();
        var patientRef = $"otp-limit-{Guid.NewGuid():N}";
        var phone = MarketPack.Current().Phone.ToE164(IntegrationFixture.NationalPhone(Random.Shared.Next(600, 999)))!; // a national-format synthetic number; the pack adds the country code
        var consent = await client.PutAsJsonAsync($"/v1/consents/{patientRef}", new { phone, language = "en", disclosureRecorded = true }, ct);
        Assert.True(consent.IsSuccessStatusCode, $"consent: {consent.StatusCode}");

        for (var i = 0; i < MessagingApi.SignInCodesPerHour; i++)
        {
            var sent = await client.PostAsJsonAsync("/v1/otp", new { phone, code = "123456" }, ct);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, sent.StatusCode);
        }

        var sixth = await client.PostAsJsonAsync("/v1/otp", new { phone, code = "123456" }, ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
        Assert.Contains("too-many-codes", await sixth.Content.ReadAsStringAsync(ct));
    }
}
