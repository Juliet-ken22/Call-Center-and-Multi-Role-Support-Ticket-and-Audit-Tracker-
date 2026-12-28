using SupportTracker.Core;

namespace SupportTracker.Tests;

public class TicketStatusRulesTests
{
    [Theory]
    [InlineData(TicketStatus.Open, TicketStatus.InProgress, true)]
    [InlineData(TicketStatus.Open, TicketStatus.Resolved, false)]
    [InlineData(TicketStatus.Closed, TicketStatus.InProgress, false)]
    public void CanMove_follows_the_workflow(TicketStatus from, TicketStatus to, bool expected)
    {
        Assert.Equal(expected, TicketStatusRules.CanMove(from, to));
    }

    [Fact]
    public void Only_admin_can_reopen_a_closed_ticket()
    {
        Assert.True(TicketStatusRules.CanReopen(TicketStatus.Closed, isAdmin: true));
        Assert.False(TicketStatusRules.CanReopen(TicketStatus.Closed, isAdmin: false));
    }
}