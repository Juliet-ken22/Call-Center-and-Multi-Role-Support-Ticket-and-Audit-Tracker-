using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupportTracker.Api.Controllers;
using SupportTracker.Core;
using SupportTracker.Infrastructure;
using SupportTracker.Api.Services;

namespace SupportTracker.Tests;

public class TicketPermissionTests
{
    // A fresh database for each test, holding one ticket
    private static AppDbContext NewDb(string? agentId = null)
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Tickets.Add(new Ticket { Id = 1, CustomerId = "customer1", AssignedAgentId = agentId });
        db.SaveChanges();
        return db;
    }

    // A controller that behaves as if this user is logged in
    private static TicketsController As(AppDbContext db, string userId, string role)
    {
        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId), new Claim(ClaimTypes.Role, role)], "test");
        return new TicketsController(new TicketService(db, null!))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    [Fact]
    public async Task Customer_cannot_see_another_customers_ticket()
    {
        var result = await As(NewDb(), "customer2", "Customer").Get(1);
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Claiming_a_ticket_writes_an_audit_record()
    {
        var db = NewDb();
        await As(db, "agent1", "Agent").Claim(1);
        Assert.Equal("Assigned", db.AuditLogs.Single().Action);
    }

    [Fact]
    public async Task Agent_cannot_claim_an_assigned_ticket()
    {
        var result = await As(NewDb("agent1"), "agent2", "Agent").Claim(1);
        Assert.IsType<ConflictObjectResult>(result);
    }

    [Theory]
    [InlineData("Claim", "Agent")]
    [InlineData("Assign", "Admin")]
    [InlineData("Reopen", "Admin")]
    [InlineData("Escalate", "Agent,Admin")]
    public void Actions_allow_the_right_roles(string method, string roles)
    {
        var attribute = typeof(TicketsController).GetMethod(method)!
            .GetCustomAttributes<AuthorizeAttribute>().Single();
        Assert.Equal(roles, attribute.Roles);
    }
}