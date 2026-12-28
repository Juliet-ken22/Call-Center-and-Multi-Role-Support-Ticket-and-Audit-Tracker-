using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace SupportTracker.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = "Admin")]
public class UsersController(UserManager<IdentityUser> users) : ControllerBase
{
    [HttpGet("agents")]
    public async Task<IActionResult> Agents() =>
        Ok((await users.GetUsersInRoleAsync("Agent")).Select(u => new { u.Id, u.Email }));
}