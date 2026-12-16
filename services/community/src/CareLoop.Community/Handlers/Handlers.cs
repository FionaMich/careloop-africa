using CareLoop.Community.Contracts;
using CareLoop.Community.Domain;
using CareLoop.Community.Infrastructure;
using CareLoop.Platform.Messaging;
using Microsoft.EntityFrameworkCore;

namespace CareLoop.Community.Handlers;

public static class CommunityTaskRequestedHandler
{
    /// <summary>Daily cap per worker (EC-LOOP-06): past the cap a task is due the next working day, so one worker is never handed forty visits for today.</summary>
    public const int TasksPerChpPerDay = 8;

    public static async Task Handle(CommunityTaskRequested m, CommunityDb db, TimeProvider clock, CancellationToken ct)
    {
        if (!await db.TryClaimAsync(m, nameof(CommunityTaskRequestedHandler), ct)) return;
        if (await db.Tasks.AnyAsync(t => t.LoopId == m.LoopId && t.Status == Domain.TaskStatus.Open, ct)) return;
        var chp = (await db.Assignments.FindAsync([m.PatientRef], ct))?.ChpRef ?? "unassigned";
        var day = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        while (await db.Tasks.CountAsync(t => t.ChpRef == chp && t.Status == Domain.TaskStatus.Open && t.DueOn == day, ct) >= TasksPerChpPerDay)
        {
            day = day.AddDays(1);
        }

        db.Tasks.Add(new FollowUpTask { LoopId = m.LoopId, PatientRef = m.PatientRef, ChpRef = chp, LoopType = m.Type, ReasonCode = m.ReasonCode, Why = m.Why, Status = Domain.TaskStatus.Open, CreatedAt = clock.GetUtcNow(), DueOn = day });
    }
}

public static class LoopClosedHandler
{
    /// <summary>A loop closed at the facility cancels the worker's task, so nobody walks to a house for nothing.</summary>
    public static async Task Handle(LoopClosed m, CommunityDb db, TimeProvider clock, CancellationToken ct)
    {
        if (!await db.TryClaimAsync(m, nameof(LoopClosedHandler), ct)) return;
        foreach (var t in await db.Tasks.Where(t => t.LoopId == m.LoopId && t.Status == Domain.TaskStatus.Open).ToListAsync(ct))
        {
            t.Status = Domain.TaskStatus.Cancelled;
            t.Outcome = $"closed-at-facility:{m.Reason}";
            t.CompletedAt = clock.GetUtcNow();
        }
    }
}
