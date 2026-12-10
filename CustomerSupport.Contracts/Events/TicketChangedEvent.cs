namespace CustomerSupport.Contracts.Events;

public sealed record TicketChangedEvent(
    Guid TicketId,
    Guid SubmittedByUserId,
    string Status,
    Guid? AssignedUserId,
    Guid? AssignedGroupId,
    DateTimeOffset ChangedAt);
