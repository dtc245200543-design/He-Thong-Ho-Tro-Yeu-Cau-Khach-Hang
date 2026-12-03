namespace CustomerSupport.SupportApi.Persistence.Entities;

public sealed class SupportGroup
{
    public Guid SupportGroupId { get; set; }

    public required string Name { get; set; }

    public ICollection<Ticket> AssignedTickets { get; } = new List<Ticket>();
}
