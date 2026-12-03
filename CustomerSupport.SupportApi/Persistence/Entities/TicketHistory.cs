namespace CustomerSupport.SupportApi.Persistence.Entities;

public sealed class TicketHistory
{
    public Guid TicketHistoryId { get; set; }

    public Guid TicketId { get; set; }

    public Guid? ChangedByUserId { get; set; }

    public required string ChangeType { get; set; }

    public TicketStatus? OldStatus { get; set; }

    public TicketStatus? NewStatus { get; set; }

    public Guid? OldAssignedUserId { get; set; }

    public Guid? NewAssignedUserId { get; set; }

    public Guid? OldAssignedGroupId { get; set; }

    public Guid? NewAssignedGroupId { get; set; }

    public DateTimeOffset ChangedAt { get; set; }

    public Ticket Ticket { get; set; } = null!;

    public User? ChangedByUser { get; set; }
}
