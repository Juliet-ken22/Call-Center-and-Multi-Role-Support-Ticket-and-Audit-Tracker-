namespace SupportTracker.Core;

public static class TicketStatusRules
{
    public static bool CanMove(TicketStatus from, TicketStatus to) => (from, to) switch
    {
        (TicketStatus.Open, TicketStatus.InProgress) => true,
        (TicketStatus.InProgress, TicketStatus.Escalated) => true,
        (TicketStatus.InProgress, TicketStatus.Resolved) => true,
        (TicketStatus.Escalated, TicketStatus.Resolved) => true,
        (TicketStatus.Resolved, TicketStatus.Closed) => true,
        (TicketStatus.Resolved, TicketStatus.InProgress) => true, // problem came back
        _ => false
    };

    // Reopening is a separate action, only for an Admin
    public static bool CanReopen(TicketStatus current, bool isAdmin) =>
        isAdmin && current == TicketStatus.Closed;
}