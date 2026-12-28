namespace SupportTracker.Core;

public class Ticket
{
    public int Id { get; set; }
    public string CustomerId { get; set; } = "";
    public string CustomerReference { get; set; } = "";  // phone or reference number
    public string Subject { get; set; } = "";
    public string Description { get; set; } = "";
    public TicketCategory Category { get; set; }
    public TicketPriority Priority { get; set; }
    public TicketStatus Status { get; set; } = TicketStatus.Open;
    public string? AssignedAgentId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime DueAtUtc { get; set; }
    public bool IsOverdue { get; set; }
    [System.ComponentModel.DataAnnotations.Timestamp]
    public byte[] RowVersion { get; set; } = [];
}