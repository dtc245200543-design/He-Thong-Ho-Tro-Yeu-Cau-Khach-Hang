namespace CustomerSupport.AssignmentWorker.Persistence.Entities;

public sealed class Ticket
{
    public Guid TicketId { get; set; }

    public Guid SubmittedByUserId { get; set; }

    public string Status { get; set; } = null!;

    public Guid? AssignedUserId { get; set; }

    public Guid? AssignedGroupId { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
