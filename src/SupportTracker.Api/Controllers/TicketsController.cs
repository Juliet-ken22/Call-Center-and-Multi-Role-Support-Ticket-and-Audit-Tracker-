using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupportTracker.Api.Services;
using SupportTracker.Core;

namespace SupportTracker.Api.Controllers;

public record CreateTicketRequest(
    [Required, StringLength(30)] string CustomerReference,
    [Required, StringLength(150)] string Subject,
    [Required, StringLength(2000)] string Description,
    [Required] TicketCategory? Category,
    [Required] TicketPriority? Priority);
public record ChangeStatusRequest([Required] TicketStatus? Status);
public record AssignRequest([Required] string AgentId);
public record EscalateRequest([Required] TicketPriority? Priority);

// Handles HTTP only; the rules live in TicketService
[ApiController]
[Route("api/tickets")]
[Authorize]
public class TicketsController(TicketService tickets) : ControllerBase
{
    private Actor Me => new(
        User.FindFirstValue(ClaimTypes.NameIdentifier)!,
        User.FindFirstValue(ClaimTypes.Role)!);

    private IActionResult Respond(TicketResult result) => result.Outcome switch
    {
        Outcome.Ok => Ok(result.Ticket),
        Outcome.NotFound => NotFound(),
        Outcome.Forbidden => Forbid(),
        Outcome.Conflict => Conflict(result.Error),
        _ => BadRequest(result.Error)
    };

    [HttpPost]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Create(CreateTicketRequest request)
    {
        var ticket = await tickets.CreateAsync(Me, request.CustomerReference, request.Subject,
            request.Description, request.Category!.Value, request.Priority!.Value);
        return CreatedAtAction(nameof(Get), new { id = ticket.Id }, ticket);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var ticket = await tickets.GetAsync(Me, id);
        return ticket is null ? NotFound() : Ok(ticket);
    }

    [HttpGet]
    public async Task<IActionResult> List(
        TicketStatus? status, TicketPriority? priority, TicketCategory? category,
        string? agentId, bool? overdue, int page = 1, int pageSize = 10)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var (total, items) = await tickets.ListAsync(
            Me, status, priority, category, agentId, overdue, page, pageSize);
        return Ok(new { total, page, pageSize, items });
    }

    [HttpPost("{id:int}/claim")]
    [Authorize(Roles = "Agent")]
    public async Task<IActionResult> Claim(int id) => Respond(await tickets.ClaimAsync(Me, id));

    [HttpPut("{id:int}/status")]
    [Authorize(Roles = "Agent")]
    public async Task<IActionResult> ChangeStatus(int id, ChangeStatusRequest request) =>
        Respond(await tickets.ChangeStatusAsync(Me, id, request.Status!.Value));

    [HttpPost("{id:int}/reopen")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Reopen(int id) => Respond(await tickets.ReopenAsync(Me, id));

    [HttpPut("{id:int}/assign")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Assign(int id, AssignRequest request) =>
        Respond(await tickets.AssignAsync(Me, id, request.AgentId));

    [HttpPut("{id:int}/priority")]
    [Authorize(Roles = "Agent,Admin")]
    public async Task<IActionResult> Escalate(int id, EscalateRequest request) =>
        Respond(await tickets.EscalateAsync(Me, id, request.Priority!.Value));

    [HttpGet("{id:int}/history")]
    public async Task<IActionResult> History(int id)
    {
        var history = await tickets.HistoryAsync(Me, id);
        return history is null ? NotFound() : Ok(history);
    }
}