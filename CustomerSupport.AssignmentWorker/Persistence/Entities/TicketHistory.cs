namespace CustomerSupport.AssignmentWorker.Persistence.Entities;

public sealed class TicketHistory
{
    public Guid TicketHistoryId { get; set; }

    public Guid TicketId { get; set; }

    public Guid? ChangedByUserId { get; set; }

    public string ChangeType { get; set; } = null!;

    public string? OldStatus { get; set; }

    public string? NewStatus { get; set; }

    public Guid? OldAssignedUserId { get; set; }

    public Guid? NewAssignedUserId { get; set; }

    public Guid? OldAssignedGroupId { get; set; }

    public Guid? NewAssignedGroupId { get; set; }

    public DateTimeOffset ChangedAt { get; set; }
}
