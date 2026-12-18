using System.Security.Cryptography;
using System.Text;
using CareLoop.Markets;
using CareLoop.Messaging.Domain;
using CareLoop.Messaging.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Wolverine.EntityFrameworkCore;

namespace CareLoop.Messaging.Api;

/// <summary>
/// The three callbacks Africa's Talking makes, all form-encoded: an incoming SMS, a delivery report and a USSD step.
/// Each URL carries <c>?token=</c> (Africa's Talking does not sign callbacks); without the right token nothing is read.
/// The phone number arrives in the form, is hashed for the lookup and is never logged, stored in a URL or echoed back.
/// </summary>
public static class AfricasTalkingApi
{
    public static RouteGroupBuilder MapAfricasTalkingCallbacks(this RouteGroupBuilder v1)
    {
        var at = v1.MapGroup("/gateway/africastalking").AddEndpointFilter(RequireToken).DisableAntiforgery();
        at.MapPost("/sms", async (HttpRequest req, IDbContextOutbox<MessagingDb> outbox, Phones phones, MarketPack pack, Sender sender, CareDesk desk, TimeProvider clock, CancellationToken ct) =>
        {
            var form = await req.ReadFormAsync(ct);
            var from = form["from"].ToString();
            var text = form["text"].ToString();
            if (from.Length == 0) return Results.BadRequest();
            await MessagingApi.Inbound(new InboundSms(from, text), outbox, phones, pack, sender, desk, clock, ct);
            return Results.Ok();
        });
        at.MapPost("/delivery", async (HttpRequest req, IDbContextOutbox<MessagingDb> outbox, Sender sender, CancellationToken ct) =>
        {
            var form = await req.ReadFormAsync(ct);
            var providerId = form["id"].ToString();
            var status = form["status"].ToString();
            var row = await outbox.DbContext.Gateway.FirstOrDefaultAsync(g => g.ProviderMessageId == providerId, ct);
            if (row is null) return Results.Ok();
            row.ProviderStatus = status;
            // Success is final. Failed, Rejected and Expired are final too. Sent, Submitted and Buffered are in flight: wait.
            bool? delivered = status switch { "Success" => true, "Failed" or "Rejected" or "Expired" => false, _ => null };
            if (delivered is { } d)
            {
                row.Delivered = d;
                if (await sender.ReceiptAsync(row.MessageId, d, ct) is { } attempted) await outbox.PublishAsync(attempted);
            }

            await outbox.SaveChangesAndFlushMessagesAsync(ct);
            return Results.Ok();
        });
        at.MapPost("/ussd", async (HttpRequest req, IDbContextOutbox<MessagingDb> outbox, Phones phones, MarketPack pack, CareDesk desk, TimeProvider clock, CancellationToken ct) =>
        {
            var form = await req.ReadFormAsync(ct);
            var sessionId = form["sessionId"].ToString();
            var phone = form["phoneNumber"].ToString();
            if (sessionId.Length == 0 || phone.Length == 0) return Results.BadRequest();
            return await MessagingApi.Ussd(new UssdRequest(sessionId, phone, form["text"].ToString()), outbox, phones, pack, desk, clock, ct);
        });
        // Airtime: requestId and status (Success or Failed). Mobile data reports by transactionId.
        at.MapPost("/airtime-status", async (HttpRequest req, CareDesk desk, CancellationToken ct) =>
        {
            var form = await req.ReadFormAsync(ct);
            await desk.ProviderStatusAsync(form["requestId"].ToString(), form["status"].ToString(), ct);
            return Results.Ok();
        });
        at.MapPost("/data-status", async (HttpRequest req, CareDesk desk, CancellationToken ct) =>
        {
            var form = await req.ReadFormAsync(ct);
            var id = form["transactionId"].ToString() is { Length: > 0 } t ? t : form["requestId"].ToString();
            await desk.ProviderStatusAsync(id, form["status"].ToString(), ct);
            return Results.Ok();
        });
        // Voice: isActive=1 asks what to do (answer with XML); isActive=0 is the end of the call with its duration.
        at.MapPost("/voice", async (HttpRequest req, MessagingDb db, CareDesk desk, CancellationToken ct) =>
        {
            var form = await req.ReadFormAsync(ct);
            var sessionId = form["sessionId"].ToString();
            var call = sessionId.Length == 0 ? null : await db.Calls.FirstOrDefaultAsync(c => c.ProviderSessionId == sessionId, ct);
            if (call is null) return Results.Content(RejectCall, "application/xml");
            if (form["isActive"] == "1")
            {
                call.Status = CallStatus.Connected;
                await db.SaveChangesAsync(ct);
                return Results.Content(await desk.VoiceXmlAsync(call, ct), "application/xml");
            }

            await desk.EndCallAsync(call, int.TryParse(form["durationInSeconds"], out var seconds) ? seconds : 0, ct);
            return Results.Ok();
        });
        return v1;
    }

    private const string RejectCall = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Response><Reject/></Response>";

    private static async ValueTask<object?> RequireToken(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var expected = ctx.HttpContext.RequestServices.GetRequiredService<IOptions<AfricasTalkingOptions>>().Value.CallbackToken;
        if (string.IsNullOrEmpty(expected)) return Results.NotFound(); // no token configured: the callbacks do not exist
        var given = ctx.HttpContext.Request.Query["token"].ToString();
        var a = Encoding.UTF8.GetBytes(expected);
        var b = Encoding.UTF8.GetBytes(given);
        if (a.Length != b.Length || !CryptographicOperations.FixedTimeEquals(a, b)) return Results.Unauthorized();
        return await next(ctx);
    }
}
