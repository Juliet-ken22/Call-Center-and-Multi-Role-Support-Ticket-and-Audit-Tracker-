namespace SupportTracker.Core;

public enum InteractionType { InboundCall, OutboundCallback, Email }

public class Interaction
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public string AgentId { get; set; } = "";
    public InteractionType Type { get; set; }
    public string Notes { get; set; } = "";
    public int? DurationMinutes { get; set; }
    public string? Outcome { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}