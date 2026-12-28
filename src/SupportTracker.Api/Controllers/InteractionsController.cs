using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupportTracker.Core;
using SupportTracker.Infrastructure;

namespace SupportTracker.Api.Controllers;

public record AddNoteRequest(
    [Required] InteractionType? Type,
    [Required, StringLength(2000)] string Notes,
    [Range(0, 600)] int? DurationMinutes,
    [StringLength(200)] string? Outcome);

[ApiController]
[Route("api/tickets/{ticketId:int}/notes")]
[Authorize(Roles = "Agent,Admin")]
public class InteractionsController(AppDbContext db) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpPost]
    [Authorize(Roles = "Agent")]
    public async Task<IActionResult> Add(int ticketId, AddNoteRequest request)
    {
        if (!await db.Tickets.AnyAsync(t => t.Id == ticketId && t.AssignedAgentId == UserId))
            return NotFound();

        var note = new Interaction
        {
            TicketId = ticketId, AgentId = UserId, Type = request.Type!.Value,
            Notes = request.Notes, DurationMinutes = request.DurationMinutes, Outcome = request.Outcome
        };
        db.Interactions.Add(note);
        await db.SaveChangesAsync();
        return StatusCode(201, note);
    }

    [HttpGet]
    public async Task<IActionResult> List(int ticketId)
    {
        if (!User.IsInRole("Admin") &&
            !await db.Tickets.AnyAsync(t => t.Id == ticketId && t.AssignedAgentId == UserId))
            return NotFound();

        return Ok(await db.Interactions.Where(i => i.TicketId == ticketId)
            .OrderBy(i => i.CreatedAtUtc).ToListAsync());
    }
}