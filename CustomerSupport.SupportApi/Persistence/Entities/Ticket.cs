namespace CustomerSupport.SupportApi.Persistence.Entities;

public sealed class Ticket
{
    public Guid TicketId { get; set; }

    public Guid SubmittedByUserId { get; set; }

    public required string Content { get; set; }

    public required string Priority { get; set; }

    public TicketStatus Status { get; set; }

    public Guid? AssignedUserId { get; set; }

    public Guid? AssignedGroupId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public User SubmittedByUser { get; set; } = null!;

    public User? AssignedUser { get; set; }

    public SupportGroup? AssignedGroup { get; set; }

    public ICollection<TicketHistory> History { get; } = new List<TicketHistory>();
}
