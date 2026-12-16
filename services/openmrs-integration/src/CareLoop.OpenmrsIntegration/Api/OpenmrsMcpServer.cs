using System.ComponentModel;
using CareLoop.OpenmrsIntegration.Domain;
using CareLoop.OpenmrsIntegration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;

namespace CareLoop.OpenmrsIntegration.Api;

/// <summary>
/// The read-only OpenMRS MCP server. Every tool takes no arguments: the patient comes from the verified header the
/// gateway or the calling service forwards, never from the model. Answers carry references, codes and values only.
/// </summary>
[McpServerToolType]
public sealed class OpenmrsTools(OpenmrsIntegrationDb db, IHttpContextAccessor http, TimeProvider clock)
{
    private string Patient => OpenmrsMcp.PatientOf(http.HttpContext!);

    [McpServerTool(Name = "openmrs_patient_summary", Title = "OpenMRS patient summary", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Sex, ten-year age band, whether deceased and the last encounter date of the patient in the session. Never a name or identifier.")]
    public async Task<PatientSummaryView?> SummaryAsync(CancellationToken ct) =>
        await db.Patients.AsNoTracking().SingleOrDefaultAsync(p => p.PatientRef == Patient, ct) is { } p ? OpenmrsIntegrationApi.View(p, clock.GetUtcNow().Year) : null;

    [McpServerTool(Name = "openmrs_recent_observations", Title = "OpenMRS recent observations", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("The last 20 coded observations of the patient in the session: LOINC code, value, unit, date.")]
    public Task<List<ObservationSummary>> ObservationsAsync(CancellationToken ct) =>
        db.Observations.AsNoTracking().Where(o => o.PatientRef == Patient).OrderByDescending(o => o.EffectiveAt).Take(20).ToListAsync(ct);

    [McpServerTool(Name = "openmrs_open_referrals", Title = "OpenMRS open referrals", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Active service requests (referrals) of the patient in the session: reason code and date.")]
    public Task<List<ReferralSummary>> ReferralsAsync(CancellationToken ct) =>
        db.Referrals.AsNoTracking().Where(r => r.PatientRef == Patient && r.Status == "active").OrderByDescending(r => r.At).ToListAsync(ct);
}

public static class OpenmrsMcp
{
    public const string Path = "/mcp";
    public const string PatientHeader = "X-CareLoop-Patient-Ref";

    public static IServiceCollection AddOpenmrsMcp(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddMcpServer(o => o.ServerInfo = new() { Name = "careloop-openmrs", Version = "1.0.0" })
            .WithHttpTransport(o => o.Stateless = true)
            .WithTools<OpenmrsTools>();
        return services;
    }

    public static WebApplication MapOpenmrsMcp(this WebApplication app)
    {
        app.MapMcp(Path).AddEndpointFilter(RequirePatient);
        return app;
    }

    public static string PatientOf(HttpContext context) => context.Request.Headers[PatientHeader].ToString();

    // A UUID-shaped reference only: a name or a phone number in the header is refused before any tool runs.
    private static ValueTask<object?> RequirePatient(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        Guid.TryParse(context.HttpContext.Request.Headers[PatientHeader], out var id) && id != Guid.Empty
            ? next(context)
            : ValueTask.FromResult<object?>(Results.Problem(statusCode: 401, title: "Patient reference required", detail: $"Send the OpenMRS patient uuid in {PatientHeader}."));
}
