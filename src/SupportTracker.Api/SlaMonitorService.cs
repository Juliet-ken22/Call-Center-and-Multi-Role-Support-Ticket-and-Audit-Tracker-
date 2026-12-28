using Microsoft.EntityFrameworkCore;
using SupportTracker.Core;
using SupportTracker.Infrastructure;

namespace SupportTracker.Api;

public class SlaMonitorService(IServiceScopeFactory scopes, IConfiguration config,
    ILogger<SlaMonitorService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var minutes = config.GetValue("Sla:IntervalMinutes", 1);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(minutes));

        do
        {
            try { await CheckAsync(stop); }
            catch (Exception ex) when (!stop.IsCancellationRequested)
            {
                logger.LogError(ex, "SLA check failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stop));
    }

    private async Task CheckAsync(CancellationToken stop)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        var soon = now.AddMinutes(30);

        var tickets = await db.Tickets.Where(t => !t.IsOverdue && t.DueAtUtc <= soon
            && t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed).ToListAsync(stop);

        foreach (var ticket in tickets)
        {
            if (ticket.DueAtUtc > now)
            {
                logger.LogWarning("Ticket {TicketId} is close to its SLA deadline", ticket.Id);
                continue;
            }

            ticket.IsOverdue = true;
            db.AuditLogs.Add(new AuditLog
            {
                EntityType = "Ticket", EntityId = ticket.Id, Action = "SlaBreached",
                PerformedByUserId = "System", Role = "System", OldValue = "False", NewValue = "True"
            });
        }

        await db.SaveChangesAsync(stop);
    }
}