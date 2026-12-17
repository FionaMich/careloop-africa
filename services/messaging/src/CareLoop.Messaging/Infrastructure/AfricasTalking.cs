using System.Net.Http.Headers;
using System.Text.Json;
using CareLoop.Messaging.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CareLoop.Messaging.Infrastructure;

/// <summary>
/// Africa's Talking, the SMS and USSD gateway available in all three markets. Sandbox by default: the username
/// "sandbox" and the sandbox host send nothing to a real phone; messages appear in Africa's Talking's own simulator.
/// The API key comes from user secrets or the environment, never from a file in the repository (ADR 0006).
/// </summary>
public sealed class AfricasTalkingOptions
{
    public const string Section = "AfricasTalking";
    public const string ProviderName = "africastalking";

    public string Username { get; set; } = "sandbox";
    public string BaseUrl { get; set; } = "https://api.sandbox.africastalking.com";
    public string? ApiKey { get; set; }
    /// <summary>Sender id or short code. Empty in the sandbox, where Africa's Talking picks one.</summary>
    public string? From { get; set; }
    /// <summary>Africa's Talking does not sign callbacks, so each callback URL carries this token and nothing is accepted without it.</summary>
    public string? CallbackToken { get; set; }

    public bool Enabled => !string.IsNullOrWhiteSpace(ApiKey);
}

public sealed record GatewaySendResult(bool Accepted, string? ProviderMessageId, string Status);

/// <summary>The HTTP client for one call: POST /version1/messaging. Nothing here logs the number or the text.</summary>
public sealed class AfricasTalkingGateway(HttpClient http, IOptions<AfricasTalkingOptions> options, ILogger<AfricasTalkingGateway> logger)
{
    private readonly AfricasTalkingOptions o = options.Value;

    public async Task<GatewaySendResult> SendAsync(string e164, string text, CancellationToken ct)
    {
        var form = new Dictionary<string, string> { ["username"] = o.Username, ["to"] = e164, ["message"] = text };
        if (!string.IsNullOrWhiteSpace(o.From)) form["from"] = o.From;
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(o.BaseUrl), "/version1/messaging")) { Content = new FormUrlEncodedContent(form) };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.TryAddWithoutValidation("apiKey", o.ApiKey);

        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Africa's Talking refused a send with HTTP {Status}", (int)response.StatusCode);
            return new GatewaySendResult(false, null, $"http-{(int)response.StatusCode}");
        }

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var recipient = doc.RootElement.GetProperty("SMSMessageData").GetProperty("Recipients").EnumerateArray().FirstOrDefault();
        if (recipient.ValueKind != JsonValueKind.Object)
        {
            logger.LogWarning("Africa's Talking accepted the call but listed no recipient");
            return new GatewaySendResult(false, null, "no-recipient");
        }

        // 100 processed, 101 sent, 102 queued; anything else is a refusal such as 403 insufficient balance or 406 blacklisted.
        var code = recipient.TryGetProperty("statusCode", out var sc) ? sc.GetInt32() : 0;
        var status = recipient.TryGetProperty("status", out var st) ? st.GetString() ?? "" : "";
        var id = recipient.TryGetProperty("messageId", out var mid) ? mid.GetString() : null;
        return new GatewaySendResult(code is 100 or 101 or 102, id, status);
    }
}

/// <summary>
/// Moves rows from the gateway outbox to Africa's Talking. Only runs when an API key is configured; with the fake gateway
/// the outbox is the phone simulator and nothing leaves the laptop. The number is decrypted here, used for the call and dropped.
/// shortcut: one replica sends; a second replica would double-send until a lease and fencing token are added (AGENTS.md section 9), before any multi-replica deployment.
/// </summary>
public sealed class GatewayDispatcher(IServiceScopeFactory scopes, IOptions<AfricasTalkingOptions> options, ILogger<GatewayDispatcher> logger) : BackgroundService
{
    public const int MaxSendAttempts = 3;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;
        logger.LogInformation("Gateway dispatcher started against {Host} as {Username}", new Uri(options.Value.BaseUrl).Host, options.Value.Username);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                await DispatchOnceAsync(scope.ServiceProvider.GetRequiredService<MessagingDb>(), scope.ServiceProvider.GetRequiredService<AfricasTalkingGateway>(), scope.ServiceProvider.GetRequiredService<Phones>(), scope.ServiceProvider.GetRequiredService<TimeProvider>(), logger, stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Gateway dispatch failed; will retry");
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken).ContinueWith(_ => { }, CancellationToken.None);
        }
    }

    /// <summary>One pass over everything not yet handed to the provider. Returns how many rows were accepted.</summary>
    public static async Task<int> DispatchOnceAsync(MessagingDb db, AfricasTalkingGateway gateway, Phones phones, TimeProvider clock, ILogger logger, CancellationToken ct)
    {
        var pending = await db.Gateway.Where(g => g.ProviderMessageId == null && g.SendAttempts < MaxSendAttempts).OrderBy(g => g.SentAt).Take(20).ToListAsync(ct);
        var accepted = 0;
        foreach (var row in pending)
        {
            var consent = await db.Consents.AsNoTracking().FirstOrDefaultAsync(c => c.PhoneHash == row.PhoneHash, ct);
            row.SendAttempts++;
            if (consent is null)
            {
                row.ProviderStatus = "no-consent-row";
                continue;
            }

            var result = await gateway.SendAsync(phones.Unprotect(consent.PhoneEncrypted), row.Text, ct);
            row.ProviderStatus = result.Status;
            if (result.Accepted)
            {
                row.ProviderMessageId = result.ProviderMessageId;
                accepted++;
            }
            else
            {
                logger.LogWarning("Gateway outbox row {RowId} for message {MessageId} not accepted: {Status} (attempt {Attempt})", row.Id, row.MessageId, result.Status, row.SendAttempts);
            }
        }

        await db.SaveChangesAsync(ct);
        return accepted;
    }
}
