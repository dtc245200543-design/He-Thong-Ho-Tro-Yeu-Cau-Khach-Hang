namespace CustomerSupport.Contracts.Events;

public sealed record TicketCreatedEvent(
    Guid TicketId,
    Guid SubmittedByUserId,
    string Content,
    string Priority,
    string Status,
    DateTimeOffset CreatedAt);
