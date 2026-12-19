using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using CareLoop.Markets;
using CareLoop.Messaging.Contracts;
using CareLoop.Messaging.Domain;
using CareLoop.Messaging.Handlers;
using CareLoop.Messaging.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace CareLoop.Messaging.Tests;

/// <summary>The care desk against the real service and database, with the fake gateway: campaigns, codes, rewards, calls and chat.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class CareDeskTests(IntegrationFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact, Trait("Category", "EdgeCase")]
    public async Task EC_MSG_013_a_campaign_reaches_only_patients_who_said_yes_to_campaigns()
    {
        using var client = fixture.App.CreateClient();
        var (yes, _) = await PatientAsync(client, campaigns: true);
        var (no, _) = await PatientAsync(client, campaigns: false);
        var id = await DraftAsync(client, "Nurse Achieng");

        var approved = await client.PostAsJsonAsync($"/v1/care/campaigns/{id}/approve", new { by = "Dr Otieno", code = await CodeAsync(client, $"/v1/care/campaigns/{id}") }, Ct);

        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        Assert.Equal(1, await CountAsync(yes, "campaign-health-day"));
        Assert.Equal(0, await CountAsync(no, "campaign-health-day"));
    }

    [Fact, Trait("Category", "EdgeCase")]
    public async Task EC_MSG_014_the_person_who_drafted_a_campaign_cannot_approve_it()
    {
        using var client = fixture.App.CreateClient();
        var id = await DraftAsync(client, "Nurse Achieng");

        var same = await client.PostAsJsonAsync($"/v1/care/campaigns/{id}/approve", new { by = " nurse achieng ", code = "000000" }, Ct);

        Assert.Equal("same-person", await ReasonAsync(same));
        await using var scope = fixture.App.Services.CreateAsyncScope();
        Assert.Equal(CampaignStatus.Draft, (await scope.ServiceProvider.GetRequiredService<MessagingDb>().Campaigns.SingleAsync(c => c.Id == id, Ct)).Status);
    }

    [Fact, Trait("Category", "EdgeCase")]
    public async Task EC_MSG_015_a_wrong_expired_or_overtried_code_is_refused_and_a_right_one_works_once()
    {
        using var client = fixture.App.CreateClient();
        var id = await DraftAsync(client, "Nurse Achieng");
        var path = $"/v1/care/campaigns/{id}";
        var first = await CodeAsync(client, path);
        Assert.Equal("code-wrong", await ReasonAsync(await Approve(client, path, Wrong(first))));

        await using (var scope = fixture.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MessagingDb>();
            await db.ApprovalCodes.Where(a => a.Purpose == $"campaign:{id}").ExecuteUpdateAsync(u => u.SetProperty(a => a.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1)), Ct);
        }

        Assert.Equal("code-expired", await ReasonAsync(await Approve(client, path, first)));

        var second = await CodeAsync(client, path);
        for (var i = 0; i < CareDesk.CodeTries; i++) await Approve(client, path, Wrong(second));
        Assert.Equal("code-locked", await ReasonAsync(await Approve(client, path, second)));

        var third = await CodeAsync(client, path);
        Assert.Equal(HttpStatusCode.OK, (await Approve(client, path, third)).StatusCode);
        Assert.Equal("already-decided", await ReasonAsync(await Approve(client, path, third)));
    }

    [Fact, Trait("Category", "EdgeCase"), Trait("Category", "Regression")]
    public async Task EC_MSG_016_a_loop_closed_with_evidence_proposes_one_airtime_reward_even_when_the_event_arrives_twice()
    {
        using var client = fixture.App.CreateClient();
        var (patientRef, _) = await PatientAsync(client);
        var closed = new LoopClosed(Guid.NewGuid(), patientRef, "AbnormalBp", "Seen", "Observation/obs-1");
        var noEvidence = new LoopClosed(Guid.NewGuid(), patientRef, "AbnormalBp", "Seen", null);

        await HandleAsync(closed);
        await HandleAsync(closed);
        await HandleAsync(noEvidence);

        await using var scope = fixture.App.Services.CreateAsyncScope();
        var rewards = await scope.ServiceProvider.GetRequiredService<MessagingDb>().Rewards.Where(r => r.PatientRef == patientRef).ToListAsync(Ct);
        var reward = Assert.Single(rewards);
        Assert.Equal((RewardKind.Airtime, RewardStatus.Proposed, closed.LoopId), (reward.Kind, reward.Status, reward.LoopId));
        Assert.Equal(MarketPack.Current().Rewards!.Airtime, reward.Amount);
    }

    [Theory, Trait("Category", "EdgeCase"), Trait("Category", "Regression")]
    [InlineData("Died")]
    [InlineData("Duplicate")]
    [InlineData("Declined")]
    [InlineData("DataErrorResolved")]
    public async Task EC_MSG_026_a_loop_closed_for_any_reason_but_care_given_proposes_no_reward_even_with_evidence(string reason)
    {
        using var client = fixture.App.CreateClient();
        var (patientRef, _) = await PatientAsync(client);

        await HandleAsync(new LoopClosed(Guid.NewGuid(), patientRef, "AbnormalBp", reason, "Patient/deceased-record"));

        await using var scope = fixture.App.Services.CreateAsyncScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<MessagingDb>().Rewards.AnyAsync(r => r.PatientRef == patientRef, Ct),
            $"a loop closed as {reason} proposed airtime to the patient's phone (issue #19)");
    }

    [Fact, Trait("Category", "EdgeCase")]
    public async Task EC_MSG_017_airtime_past_the_clinic_daily_cap_is_refused_before_any_code_is_spent()
    {
        using var client = fixture.App.CreateClient();
        var (patientRef, _) = await PatientAsync(client);
        var rewardId = await ProposedRewardAsync(patientRef);
        Guid filler;
        await using (var scope = fixture.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MessagingDb>();
            var spent = await scope.ServiceProvider.GetRequiredService<CareDesk>().AirtimeTodayAsync(Ct);
            var cap = MarketPack.Current().Rewards!.AirtimeDailyCap;
            var row = new Reward { LoopId = Guid.NewGuid(), PatientRef = patientRef, Kind = RewardKind.Airtime, Amount = cap - spent - 1, Unit = MarketPack.Current().Rewards!.Currency, ProposedBy = "test", Status = RewardStatus.Delivered, DecidedAt = DateTimeOffset.UtcNow };
            db.Rewards.Add(row);
            await db.SaveChangesAsync(Ct);
            filler = row.Id;
        }

        try
        {
            var refused = await client.PostAsJsonAsync($"/v1/care/rewards/{rewardId}/approve", new { by = "Dr Otieno", code = "123456" }, Ct);
            Assert.Equal("daily-cap", await ReasonAsync(refused));
        }
        finally
        {
            await using var scope = fixture.App.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<MessagingDb>().Rewards.Where(r => r.Id == filler).ExecuteUpdateAsync(u => u.SetProperty(r => r.Status, RewardStatus.Rejected), Ct);
        }
    }

    [Fact, Trait("Category", "EdgeCase")]
    public async Task EC_MSG_018_the_thank_you_sms_goes_only_after_the_top_up_is_delivered_never_after_a_failure()
    {
        using var client = fixture.App.CreateClient();
        var (approvedRef, _) = await PatientAsync(client);
        var rewardId = await ProposedRewardAsync(approvedRef);
        var ok = await client.PostAsJsonAsync($"/v1/care/rewards/{rewardId}/approve", new { by = "Dr Otieno", code = await CodeAsync(client, $"/v1/care/rewards/{rewardId}") }, Ct);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(1, await CountAsync(approvedRef, "reward-airtime"));

        var (failedRef, _) = await PatientAsync(client);
        var requestId = $"ATQid_{Guid.NewGuid():N}";
        await using (var scope = fixture.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MessagingDb>();
            db.Rewards.Add(new Reward { LoopId = Guid.NewGuid(), PatientRef = failedRef, Kind = RewardKind.Airtime, Amount = 50, Unit = MarketPack.Current().Rewards!.Currency, ProposedBy = "test", Status = RewardStatus.Sent, ProviderRequestId = requestId, DecidedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(Ct);
        }

        var callback = await client.PostAsync(Callback("/airtime-status"), Form(("requestId", requestId), ("status", "Failed"), ("phoneNumber", "+200000000001")), Ct);

        Assert.Equal(HttpStatusCode.OK, callback.StatusCode);
        Assert.Equal(0, await CountAsync(failedRef, "reward-airtime"));
        await using var check = fixture.App.Services.CreateAsyncScope();
        Assert.Equal(RewardStatus.Failed, (await check.ServiceProvider.GetRequiredService<MessagingDb>().Rewards.SingleAsync(r => r.ProviderRequestId == requestId, Ct)).Status);
    }

    [Fact, Trait("Category", "EdgeCase")]
    public async Task EC_MSG_019_a_call_back_is_queued_once_greets_neutrally_and_a_missed_call_leaves_a_neutral_sms()
    {
        using var client = fixture.App.CreateClient();
        var (patientRef, phone) = await PatientAsync(client);
        await client.PostAsJsonAsync("/v1/ussd", new { sessionId = $"s-{Guid.NewGuid():N}", phoneNumber = phone, text = "3" }, Ct);
        await client.PostAsJsonAsync("/v1/ussd", new { sessionId = $"s-{Guid.NewGuid():N}", phoneNumber = phone, text = "3" }, Ct);

        Guid callId;
        await using (var scope = fixture.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MessagingDb>();
            var call = Assert.Single(await db.Calls.Where(c => c.PatientRef == patientRef).ToListAsync(Ct));
            callId = call.Id;
        }

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/v1/care/calls/{callId}/dial", new { by = "Nurse Achieng" }, Ct)).StatusCode);
        var session = $"ATVId_{Guid.NewGuid():N}";
        await using (var scope = fixture.App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<MessagingDb>().Calls.Where(c => c.Id == callId).ExecuteUpdateAsync(u => u.SetProperty(c => c.ProviderSessionId, session), Ct);
        }

        var answer = await client.PostAsync(Callback("/voice"), Form(("sessionId", session), ("isActive", "1"), ("direction", "Outbound")), Ct);
        var xml = await answer.Content.ReadAsStringAsync(Ct);
        Assert.Equal("application/xml", answer.Content.Headers.ContentType!.MediaType);
        Assert.Contains("<Say voice=", xml);
        Assert.Contains("<Dial ", xml);
        Assert.Null(MarketPack.Current().RevealingWord(xml));

        await client.PostAsync(Callback("/voice"), Form(("sessionId", session), ("isActive", "0"), ("durationInSeconds", "0")), Ct);
        Assert.Equal(1, await CountAsync(patientRef, "call-missed"));
    }

    [Fact, Trait("Category", "EdgeCase")]
    public async Task EC_MSG_020_patient_words_are_stored_encrypted_acknowledged_once_and_a_revealing_reply_is_refused()
    {
        using var client = fixture.App.CreateClient();
        var (patientRef, phone) = await PatientAsync(client);
        const string words = "I have been feeling dizzy since yesterday";

        await client.PostAsJsonAsync("/v1/gateway/inbound", new { from = phone, text = words }, Ct);
        await client.PostAsJsonAsync("/v1/gateway/inbound", new { from = phone, text = "and my head hurts" }, Ct);

        await using (var scope = fixture.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MessagingDb>();
            var stored = await db.Chats.Where(c => c.PatientRef == patientRef).ToListAsync(Ct);
            Assert.Equal(2, stored.Count);
            Assert.All(stored, c => Assert.DoesNotContain("dizzy", c.TextEncrypted));
        }

        Assert.Equal(1, await CountAsync(patientRef, "chat-received"));
        var revealing = await client.PostAsJsonAsync($"/v1/care/chats/{patientRef}/reply", new { by = "Nurse Achieng", text = "Please bring your HIV card" }, Ct);
        Assert.Equal("would-reveal", await ReasonAsync(revealing));
        var plain = await client.PostAsJsonAsync($"/v1/care/chats/{patientRef}/reply", new { by = "Nurse Achieng", text = "Please come in tomorrow morning, we will see you first" }, Ct);
        Assert.Equal(HttpStatusCode.OK, plain.StatusCode);
        Assert.Equal(1, await CountAsync(patientRef, "staff-reply"));
    }

    [Fact]
    public async Task a_patient_with_an_open_loop_who_presses_3_on_ussd_is_queued_for_a_call_back_against_that_loop()
    {
        using var client = fixture.App.CreateClient();
        var (patientRef, phone) = await PatientAsync(client);
        var loopId = Guid.NewGuid();
        await using (var scope = fixture.App.Services.CreateAsyncScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<Sender>();
            await sender.SendAsync(loopId, patientRef, "visit-reminder", new Dictionary<string, string> { ["day"] = "Mon 11 Jan", ["ussd"] = "*384#" }, Ct);
            await scope.ServiceProvider.GetRequiredService<MessagingDb>().SaveChangesAsync(Ct);
        }

        var reply = await client.PostAsJsonAsync("/v1/ussd", new { sessionId = $"s-{Guid.NewGuid():N}", phoneNumber = phone, text = "3" }, Ct);

        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        await using var check = fixture.App.Services.CreateAsyncScope();
        var call = Assert.Single(await check.ServiceProvider.GetRequiredService<MessagingDb>().Calls.Where(c => c.PatientRef == patientRef).ToListAsync(Ct));
        Assert.Equal(loopId, call.LoopId);
    }

    [Fact, Trait("Category", "EdgeCase"), Trait("Category", "Regression")]
    public async Task EC_MSG_023_two_patients_on_one_phone_both_reach_the_menu_and_one_stop_word_opts_both_out()
    {
        using var client = fixture.App.CreateClient();
        var (first, phone) = await PatientAsync(client);
        var second = $"desk-{Guid.NewGuid():N}";
        var shared = await client.PutAsJsonAsync($"/v1/consents/{second}", new { phone, language = "en", disclosureRecorded = true }, Ct);
        Assert.True(shared.IsSuccessStatusCode, $"consent: {shared.StatusCode}");

        var menu = await client.PostAsJsonAsync("/v1/ussd", new { sessionId = $"s-{Guid.NewGuid():N}", phoneNumber = phone, text = "" }, Ct);
        Assert.Equal(HttpStatusCode.OK, menu.StatusCode);
        Assert.StartsWith("CON ", await menu.Content.ReadAsStringAsync(Ct));

        var stop = await client.PostAsJsonAsync("/v1/gateway/inbound", new { from = phone, text = "STOP" }, Ct);
        Assert.Equal(HttpStatusCode.Accepted, stop.StatusCode);
        await using var check = fixture.App.Services.CreateAsyncScope();
        var statuses = await check.ServiceProvider.GetRequiredService<MessagingDb>().Consents
            .Where(c => c.PatientRef == first || c.PatientRef == second).Select(c => c.Status).ToListAsync(Ct);
        Assert.Equal([ConsentStatus.Withdrawn, ConsentStatus.Withdrawn], statuses);
    }

    [Fact, Trait("Category", "EdgeCase"), Trait("Category", "Regression")]
    public async Task EC_MSG_025_on_a_shared_phone_a_reply_answers_the_last_loop_message_the_phone_received()
    {
        using var client = fixture.App.CreateClient();
        var (first, phone) = await PatientAsync(client);
        var second = $"desk-{Guid.NewGuid():N}";
        Assert.True((await client.PutAsJsonAsync($"/v1/consents/{second}", new { phone, language = "en", disclosureRecorded = true }, Ct)).IsSuccessStatusCode);
        Guid older = Guid.NewGuid(), newest = Guid.NewGuid();
        await using (var scope = fixture.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MessagingDb>();
            db.Messages.Add(new Message { PatientRef = second, LoopId = older, TemplateKey = "first-contact", Language = "en", Channel = "sms", Status = MessageStatus.Sent, CreatedAt = DateTimeOffset.UtcNow.AddHours(-2) });
            db.Messages.Add(new Message { PatientRef = first, LoopId = newest, TemplateKey = "first-contact", Language = "en", Channel = "sms", Status = MessageStatus.Sent, CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-5) });
            await db.SaveChangesAsync(Ct);
        }

        var session = $"s-{Guid.NewGuid():N}";
        foreach (var text in new[] { "", "2", "2*1", "2*1*1" })
        {
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/v1/ussd", new { sessionId = session, phoneNumber = phone, text }, Ct)).StatusCode);
        }

        var deadline = DateTime.UtcNow.AddSeconds(20);
        PatientReplied? reply = null;
        while (reply is null && DateTime.UtcNow < deadline)
        {
            reply = PatientRepliedProbeHandler.Seen.FirstOrDefault(r => r.LoopId == older || r.LoopId == newest);
            if (reply is null) await Task.Delay(100, Ct);
        }

        Assert.NotNull(reply);
        Assert.True(reply.LoopId == newest && reply.PatientRef == first,
            $"the day chosen went to loop {reply.LoopId} of {reply.PatientRef}, not to the loop of the last message this phone received (issue #16)");
    }

    [Theory, Trait("Category", "EdgeCase")]
    [InlineData("/airtime-status")]
    [InlineData("/data-status")]
    [InlineData("/voice")]
    public async Task EC_MSG_021_airtime_data_and_voice_callbacks_need_the_shared_token(string path)
    {
        using var client = fixture.App.CreateClient();
        var response = await client.PostAsync($"/v1/gateway/africastalking{path}?token=wrong", Form(("requestId", "x"), ("status", "Success")), Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static string Wrong(string code) => code == "000000" ? "111111" : "000000";

    private static Task<HttpResponseMessage> Approve(HttpClient client, string path, string code) => client.PostAsJsonAsync($"{path}/approve", new { by = "Dr Otieno", code }, Ct);

    private static string Callback(string path) => $"/v1/gateway/africastalking{path}?token={IntegrationFixture.CallbackToken}";

    private static FormUrlEncodedContent Form(params (string, string)[] fields) => new(fields.Select(f => new KeyValuePair<string, string>(f.Item1, f.Item2)));

    private static async Task<string?> ReasonAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return doc.RootElement.GetProperty("code").GetString();
    }

    private static async Task<(string PatientRef, string Phone)> PatientAsync(HttpClient client, bool campaigns = false)
    {
        var patientRef = $"desk-{Guid.NewGuid():N}";
        var phone = MarketPack.Current().Phone.ToE164(IntegrationFixture.NationalPhone(Random.Shared.Next(10000, 99999)))!;
        var consent = await client.PutAsJsonAsync($"/v1/consents/{patientRef}", new { phone, language = "en", disclosureRecorded = true, campaignsAllowed = campaigns }, Ct);
        Assert.True(consent.IsSuccessStatusCode, $"consent: {consent.StatusCode}");
        return (patientRef, phone);
    }

    private static async Task<Guid> DraftAsync(HttpClient client, string by)
    {
        var draft = await client.PostAsJsonAsync("/v1/care/campaigns", new { templateKey = "campaign-health-day", day = "Sat 9 Jan", by }, Ct);
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        return (await draft.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
    }

    /// <summary>Asks for a code and reads it where the approver would: the SMS the gateway holds for the approver's number.</summary>
    private async Task<string> CodeAsync(HttpClient client, string path)
    {
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsync($"{path}/code", null, Ct)).StatusCode);
        await using var scope = fixture.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MessagingDb>();
        var phones = scope.ServiceProvider.GetRequiredService<Phones>();
        var hash = phones.Hash(phones.Normalise(IntegrationFixture.ApproverPhone)!);
        var text = await db.Gateway.Where(g => g.PhoneHash == hash).OrderByDescending(g => g.SentAt).Select(g => g.Text).FirstAsync(Ct);
        return Regex.Match(text, @"\b\d{6}\b").Value;
    }

    private async Task HandleAsync(LoopClosed m)
    {
        // Through the bus, so Wolverine builds the real handler pipeline (a handler it cannot build dead-letters every message).
        await using var scope = fixture.App.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(m, Ct);
    }

    private async Task<Guid> ProposedRewardAsync(string patientRef)
    {
        var closed = new LoopClosed(Guid.NewGuid(), patientRef, "MissedVisit", "Seen", "Encounter/enc-1");
        await HandleAsync(closed);
        await using var scope = fixture.App.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<MessagingDb>().Rewards.SingleAsync(r => r.LoopId == closed.LoopId, Ct)).Id;
    }

    private async Task<int> CountAsync(string patientRef, string template)
    {
        await using var scope = fixture.App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<MessagingDb>().Messages.CountAsync(m => m.PatientRef == patientRef && m.TemplateKey == template && m.Status == MessageStatus.Sent, Ct);
    }
}

public static class PatientRepliedProbeHandler
{
    public static readonly System.Collections.Concurrent.ConcurrentQueue<PatientReplied> Seen = new();

    public static void Handle(PatientReplied message) => Seen.Enqueue(message);
}
