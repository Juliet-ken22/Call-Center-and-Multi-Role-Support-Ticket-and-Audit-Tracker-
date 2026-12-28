using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupportTracker.Infrastructure;

namespace SupportTracker.Api.Controllers;

[ApiController]
[Route("api/audit")]
[Authorize(Roles = "Admin")]
public class AuditController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(int page = 1) =>
        Ok(await db.AuditLogs.OrderByDescending(a => a.Id)
            .Skip((Math.Max(page, 1) - 1) * 20).Take(20).ToListAsync());
}