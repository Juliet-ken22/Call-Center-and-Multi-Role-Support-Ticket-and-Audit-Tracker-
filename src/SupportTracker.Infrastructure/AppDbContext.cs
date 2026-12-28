using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SupportTracker.Core;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace SupportTracker.Infrastructure;

public class AppDbContext : IdentityDbContext<IdentityUser>
{
    public DbSet<Interaction> Interactions => Set<Interaction>();

protected override void OnModelCreating(ModelBuilder builder)
{
    base.OnModelCreating(builder);
    // Every note must belong to a real ticket
    builder.Entity<Interaction>().HasOne<Ticket>().WithMany().HasForeignKey(i => i.TicketId);
}
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

protected override void ConfigureConventions(ModelConfigurationBuilder builder) =>
    builder.Properties<DateTime>().HaveConversion<UtcConverter>();

private class UtcConverter() : ValueConverter<DateTime, DateTime>(
    v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Ticket> Tickets => Set<Ticket>();
}