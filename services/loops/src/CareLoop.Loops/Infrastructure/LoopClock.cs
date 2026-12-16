using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wolverine.EntityFrameworkCore;

namespace CareLoop.Loops.Infrastructure;

/// <summary>
/// The escalation timer. Runs every <see cref="Interval"/>; deadlines are computed from record times, so a server that
/// was off for two days escalates what it should have and sends nothing stale (EC-OPS-01). <c>POST /v1/clock/tick</c>
/// runs one pass on demand for tests and the demo.
/// </summary>
public sealed class LoopClock(IServiceProvider services, ILogger<LoopClock> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await TickAsync(services, stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Loop clock tick failed; the next tick retries");
            }
        }
    }

    public static async Task<int> TickAsync(IServiceProvider services, CancellationToken ct)
    {
        await using var scope = services.CreateAsyncScope();
        var outbox = scope.ServiceProvider.GetRequiredService<IDbContextOutbox<LoopsDb>>();
        var commands = scope.ServiceProvider.GetRequiredService<LoopCommands>();
        var events = new List<object>();
        events.AddRange(await commands.OpenMissedAsync(ct));
        events.AddRange(await commands.EscalateDueAsync(ct));
        foreach (var e in events)
        {
            await outbox.PublishAsync(e);
        }

        await outbox.SaveChangesAndFlushMessagesAsync(ct);
        return events.Count;
    }
}
