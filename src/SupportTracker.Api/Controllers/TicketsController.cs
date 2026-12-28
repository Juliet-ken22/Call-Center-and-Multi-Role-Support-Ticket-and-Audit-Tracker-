using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupportTracker.Core;
using SupportTracker.Infrastructure;
using Microsoft.AspNetCore.Identity;

namespace SupportTracker.Api.Controllers;

public record CreateTicketRequest(
    [Required, StringLength(30)] string CustomerReference,
    [Required, StringLength(150)] string Subject,
    [Required, StringLength(2000)] string Description,
    [Required] TicketCategory? Category,
    [Required] TicketPriority? Priority);
    public record ChangeStatusRequest([Required] TicketStatus? Status);
    public record AssignRequest([Required] string AgentId);

[ApiController]
[Route("api/tickets")]
[Authorize]
public class TicketsController(AppDbContext db) : ControllerBase
{
    [HttpPost("{id:int}/claim")]
[Authorize(Roles = "Agent")]
public async Task<IActionResult> Claim(int id)
{
    var ticket = await db.Tickets.FindAsync(id);
    if (ticket is null) return NotFound();
    if (ticket.AssignedAgentId is not null) return Conflict("Ticket is already assigned.");

    ticket.AssignedAgentId = UserId;
    return await SaveWithAudit(ticket, "Assigned", null, UserId);
}

[HttpPut("{id:int}/status")]
[Authorize(Roles = "Agent")]
public async Task<IActionResult> ChangeStatus(int id, ChangeStatusRequest request)
{
    var ticket = await db.Tickets.FirstOrDefaultAsync(t => t.Id == id && t.AssignedAgentId == UserId);
    if (ticket is null) return NotFound();

    var old = ticket.Status;
    var next = request.Status!.Value;
    if (!TicketStatusRules.CanMove(old, next)) return Conflict($"Cannot move from {old} to {next}.");

    ticket.Status = next;
    return await SaveWithAudit(ticket, "StatusChanged", old.ToString(), next.ToString());
}

[HttpPost("{id:int}/reopen")]
[Authorize(Roles = "Admin")]
public async Task<IActionResult> Reopen(int id)
{
    var ticket = await db.Tickets.FindAsync(id);
    if (ticket is null) return NotFound();
    if (!TicketStatusRules.CanReopen(ticket.Status, true)) return Conflict("Only closed tickets can be reopened.");

    ticket.Status = TicketStatus.Open;
    return await SaveWithAudit(ticket, "StatusChanged", "Closed", "Open");
}

[HttpPut("{id:int}/assign")]
[Authorize(Roles = "Admin")]
public async Task<IActionResult> Assign(int id, AssignRequest request,
    [FromServices] UserManager<IdentityUser> users)
{
    var ticket = await db.Tickets.FindAsync(id);
    if (ticket is null) return NotFound();

    var agent = await users.FindByIdAsync(request.AgentId);
    if (agent is null || !await users.IsInRoleAsync(agent, "Agent")) return BadRequest("Not an agent.");

    var old = ticket.AssignedAgentId;
    ticket.AssignedAgentId = agent.Id;
    return await SaveWithAudit(ticket, old is null ? "Assigned" : "Reassigned", old, agent.Id);
}

// The change and its audit record are saved together, or not at all
private async Task<IActionResult> SaveWithAudit(Ticket ticket, string action, string? oldValue, string? newValue)
{
    db.AuditLogs.Add(new AuditLog
    {
        EntityType = "Ticket", EntityId = ticket.Id, Action = action,
        PerformedByUserId = UserId, Role = User.FindFirstValue(ClaimTypes.Role)!,
        OldValue = oldValue, NewValue = newValue
    });

    try { await db.SaveChangesAsync(); }
    catch (DbUpdateConcurrencyException) { return Conflict("Ticket changed. Reload and try again."); }

    return Ok(ticket);
}
    [System.ComponentModel.DataAnnotations.Timestamp]
    public byte[] RowVersion { get; set; } = [];
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // Each role only sees what it is allowed to see
    private IQueryable<Ticket> VisibleTickets()
    {
        if (User.IsInRole("Admin")) return db.Tickets;
        if (User.IsInRole("Agent"))
            return db.Tickets.Where(t => t.AssignedAgentId == null || t.AssignedAgentId == UserId);
        return db.Tickets.Where(t => t.CustomerId == UserId);
    }

    [HttpPost]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Create(CreateTicketRequest request)
    {
        var hours = request.Priority switch
        {
            TicketPriority.Critical => 1,
            TicketPriority.High => 4,
            TicketPriority.Medium => 8,
            _ => 24
        };

        var ticket = new Ticket
        {
            CustomerId = UserId,
            CustomerReference = request.CustomerReference,
            Subject = request.Subject,
            Description = request.Description,
            Category = request.Category!.Value,
            Priority = request.Priority!.Value,
            DueAtUtc = DateTime.UtcNow.AddHours(hours)
        };

        db.Tickets.Add(ticket);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = ticket.Id }, ticket);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var ticket = await VisibleTickets().FirstOrDefaultAsync(t => t.Id == id);
        return ticket is null ? NotFound() : Ok(ticket);
    }

    [HttpGet]
    public async Task<IActionResult> List(
        TicketStatus? status, TicketPriority? priority, TicketCategory? category,
        string? agentId, int page = 1, int pageSize = 10)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = VisibleTickets();
        if (status is not null) query = query.Where(t => t.Status == status);
        if (priority is not null) query = query.Where(t => t.Priority == priority);
        if (category is not null) query = query.Where(t => t.Category == category);
        if (agentId is not null) query = query.Where(t => t.AssignedAgentId == agentId);

        var total = await query.CountAsync();
        var items = await query.OrderByDescending(t => t.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        return Ok(new { total, page, pageSize, items });
    }
}