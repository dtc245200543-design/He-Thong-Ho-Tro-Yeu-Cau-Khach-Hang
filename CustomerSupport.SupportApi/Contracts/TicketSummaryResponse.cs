using CustomerSupport.SupportApi.Persistence.Entities;

namespace CustomerSupport.SupportApi.Contracts;

/// <summary>Ticket fields returned in collection responses.</summary>
public sealed record TicketSummaryResponse(
    Guid TicketId,
    Guid SubmittedByUserId,
    string Content,
    string Priority,
    TicketStatus Status,
    Guid? AssignedUserId,
    Guid? AssignedGroupId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
