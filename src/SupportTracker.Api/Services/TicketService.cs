using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SupportTracker.Core;
using SupportTracker.Infrastructure;

namespace SupportTracker.Api.Services;

// Who is doing the action
public record Actor(string Id, string Role);

public enum Outcome { Ok, NotFound, Forbidden, Conflict, Invalid }

public record TicketResult(Outcome Outcome, Ticket? Ticket = null, string? Error = null);

public record StatusChange(string? OldValue, string? NewValue, DateTime TimestampUtc);

public class TicketService(AppDbContext db, UserManager<IdentityUser> users)
{
    private static readonly TicketResult Missing = new(Outcome.NotFound);

    // Each role only sees what it is allowed to see
    private IQueryable<Ticket> VisibleTo(Actor actor) => actor.Role switch
    {
        "Admin" => db.Tickets,
        "Agent" => db.Tickets.Where(t => t.AssignedAgentId == null || t.AssignedAgentId == actor.Id),
        _ => db.Tickets.Where(t => t.CustomerId == actor.Id)
    };

    private static int SlaHours(TicketPriority priority) => priority switch
    {
        TicketPriority.Critical => 1,
        TicketPriority.High => 4,
        TicketPriority.Medium => 8,
        _ => 24
    };

    public Task<Ticket?> GetAsync(Actor actor, int id) =>
        VisibleTo(actor).FirstOrDefaultAsync(t => t.Id == id);

    public async Task<(int Total, List<Ticket> Items)> ListAsync(Actor actor, TicketStatus? status,
        TicketPriority? priority, TicketCategory? category, string? agentId, bool? overdue,
        int page, int pageSize)
    {
        var query = VisibleTo(actor);
        if (status is not null) query = query.Where(t => t.Status == status);
        if (priority is not null) query = query.Where(t => t.Priority == priority);
        if (category is not null) query = query.Where(t => t.Category == category);
        if (agentId is not null) query = query.Where(t => t.AssignedAgentId == agentId);
        if (overdue is not null) query = query.Where(t => t.IsOverdue == overdue);

        var total = await query.CountAsync();
        var items = await query.OrderByDescending(t => t.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return (total, items);
    }

    public async Task<Ticket> CreateAsync(Actor actor, string reference, string subject,
        string description, TicketCategory category, TicketPriority priority)
    {
        var ticket = new Ticket
        {
            CustomerId = actor.Id,
            CustomerReference = reference,
            Subject = subject,
            Description = description,
            Category = category,
            Priority = priority,
            DueAtUtc = DateTime.UtcNow.AddHours(SlaHours(priority))
        };

        // The ticket and its "Created" audit record are saved together
        using var transaction = await db.Database.BeginTransactionAsync();
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync(); // gives the ticket its Id
        await SaveWithAuditAsync(actor, ticket, "Created", null, ticket.Status.ToString());
        await transaction.CommitAsync();
        return ticket;
    }

    public async Task<TicketResult> ClaimAsync(Actor actor, int id)
    {
        var ticket = await db.Tickets.FindAsync(id);
        if (ticket is null) return Missing;
        if (ticket.AssignedAgentId is not null)
            return new(Outcome.Conflict, Error: "Ticket is already assigned.");

        ticket.AssignedAgentId = actor.Id;
        return await SaveWithAuditAsync(actor, ticket, "Assigned", null, actor.Id);
    }

    public async Task<TicketResult> ChangeStatusAsync(Actor actor, int id, TicketStatus next)
    {
        var ticket = await db.Tickets.FirstOrDefaultAsync(t => t.Id == id && t.AssignedAgentId == actor.Id);
        if (ticket is null) return Missing;

        var old = ticket.Status;
        if (!TicketStatusRules.CanMove(old, next))
            return new(Outcome.Conflict, Error: $"Cannot move from {old} to {next}.");

        ticket.Status = next;
        return await SaveWithAuditAsync(actor, ticket, "StatusChanged", old.ToString(), next.ToString());
    }

    public async Task<TicketResult> ReopenAsync(Actor actor, int id)
    {
        var ticket = await db.Tickets.FindAsync(id);
        if (ticket is null) return Missing;
        if (!TicketStatusRules.CanReopen(ticket.Status, actor.Role == "Admin"))
            return new(Outcome.Conflict, Error: "Only closed tickets can be reopened.");

        ticket.Status = TicketStatus.Open;
        return await SaveWithAuditAsync(actor, ticket, "StatusChanged", "Closed", "Open");
    }

    public async Task<TicketResult> AssignAsync(Actor actor, int id, string agentId)
    {
        var ticket = await db.Tickets.FindAsync(id);
        if (ticket is null) return Missing;

        var agent = await users.FindByIdAsync(agentId);
        if (agent is null || !await users.IsInRoleAsync(agent, "Agent"))
            return new(Outcome.Invalid, Error: "Not an agent.");

        var old = ticket.AssignedAgentId;
        ticket.AssignedAgentId = agent.Id;
        return await SaveWithAuditAsync(actor, ticket, old is null ? "Assigned" : "Reassigned", old, agent.Id);
    }

    public async Task<TicketResult> EscalateAsync(Actor actor, int id, TicketPriority next)
    {
        var ticket = await GetAsync(actor, id);
        if (ticket is null) return Missing;
        if (actor.Role == "Agent" && ticket.AssignedAgentId != actor.Id) return new(Outcome.Forbidden);

        var old = ticket.Priority;
        if (next <= old) return new(Outcome.Conflict, Error: "Priority can only be raised.");

        ticket.Priority = next;
        ticket.DueAtUtc = ticket.CreatedAtUtc.AddHours(SlaHours(next));
        return await SaveWithAuditAsync(actor, ticket, "PriorityEscalated", old.ToString(), next.ToString());
    }

    public async Task<List<StatusChange>?> HistoryAsync(Actor actor, int id)
    {
        if (await GetAsync(actor, id) is null) return null;

        return await db.AuditLogs
            .Where(a => a.EntityType == "Ticket" && a.EntityId == id && a.Action == "StatusChanged")
            .OrderBy(a => a.Id)
            .Select(a => new StatusChange(a.OldValue, a.NewValue, a.TimestampUtc))
            .ToListAsync();
    }

    // The change and its audit record are saved together, or not at all
    private async Task<TicketResult> SaveWithAuditAsync(Actor actor, Ticket ticket, string action,
        string? oldValue, string? newValue)
    {
        db.AuditLogs.Add(new AuditLog
        {
            EntityType = "Ticket", EntityId = ticket.Id, Action = action,
            PerformedByUserId = actor.Id, Role = actor.Role,
            OldValue = oldValue, NewValue = newValue
        });

        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            return new(Outcome.Conflict, Error: "Ticket changed. Reload and try again.");
        }
        return new(Outcome.Ok, ticket);
    }
}