namespace SupportTracker.Core;

public class AuditLog
{
    public int Id { get; set; }
    public string EntityType { get; set; } = "";
    public int EntityId { get; set; }
    public string Action { get; set; } = "";
    public string PerformedByUserId { get; set; } = "";
    public string Role { get; set; } = "";
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}