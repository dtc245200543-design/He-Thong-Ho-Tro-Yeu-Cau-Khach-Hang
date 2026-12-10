namespace CustomerSupport.AssignmentWorker.Persistence.Entities;

public sealed class SupportGroup
{
    public Guid SupportGroupId { get; set; }

    public string Name { get; set; } = null!;
}
