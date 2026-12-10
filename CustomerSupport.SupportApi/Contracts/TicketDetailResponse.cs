using CustomerSupport.SupportApi.Persistence.Entities;

namespace CustomerSupport.SupportApi.Contracts;

/// <summary>A ticket and its recorded change history.</summary>
public sealed record TicketDetailResponse(
    Guid TicketId,
    Guid SubmittedByUserId,
    string Content,
    string Priority,
    TicketStatus Status,
    Guid? AssignedUserId,
    Guid? AssignedGroupId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<TicketHistoryResponse> History);
