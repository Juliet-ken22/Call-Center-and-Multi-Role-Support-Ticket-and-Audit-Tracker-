using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SupportTracker.Core;

namespace SupportTracker.Infrastructure;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services, string password)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<IdentityUser>>();
        var db = services.GetRequiredService<AppDbContext>();

        foreach (var role in new[] { "Admin", "Agent", "Customer" })
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole(role));

        var accounts = new[]
        {
            ("admin@test.local", "Admin"),
            ("agent1@test.local", "Agent"),
            ("agent2@test.local", "Agent"),
            ("customer1@test.local", "Customer"),
            ("customer2@test.local", "Customer")
        };

        foreach (var (email, role) in accounts)
        {
            if (await users.FindByEmailAsync(email) is not null) continue;

            var user = new IdentityUser { UserName = email, Email = email };
            var result = await users.CreateAsync(user, password);
            if (!result.Succeeded)
                throw new Exception(string.Join("; ", result.Errors.Select(e => e.Description)));

            await users.AddToRoleAsync(user, role);
        }

        if (!await db.Tickets.AnyAsync())
        {
            var customer = await users.FindByEmailAsync("customer1@test.local");
            db.Tickets.Add(new Ticket
            {
                CustomerId = customer!.Id,
                CustomerReference = "CUST-001",
                Subject = "Internet is down",
                Description = "No connection since morning.",
                Category = TicketCategory.Technical,
                Priority = TicketPriority.High,
                DueAtUtc = DateTime.UtcNow.AddHours(4)
            });
            await db.SaveChangesAsync();
        }
    }
}