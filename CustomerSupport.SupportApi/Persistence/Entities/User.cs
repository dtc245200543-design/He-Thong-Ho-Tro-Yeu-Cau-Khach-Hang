namespace CustomerSupport.SupportApi.Persistence.Entities;

public sealed class User
{
    public Guid UserId { get; set; }

    public string? Email { get; set; }

    public string? PasswordHash { get; set; }

    public ICollection<Ticket> SubmittedTickets { get; } = new List<Ticket>();

    public ICollection<Ticket> AssignedTickets { get; } = new List<Ticket>();

    public ICollection<TicketHistory> TicketChanges { get; } = new List<TicketHistory>();
}
