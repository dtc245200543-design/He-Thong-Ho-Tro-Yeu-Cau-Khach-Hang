using CustomerSupport.SupportApi.Persistence.Entities;

namespace CustomerSupport.SupportApi.Contracts;

/// <summary>A recorded change to a ticket.</summary>
public sealed record TicketHistoryResponse(
    Guid TicketHistoryId,
    Guid? ChangedByUserId,
    string ChangeType,
    TicketStatus? OldStatus,
    TicketStatus? NewStatus,
    Guid? OldAssignedUserId,
    Guid? NewAssignedUserId,
    Guid? OldAssignedGroupId,
    Guid? NewAssignedGroupId,
    DateTimeOffset ChangedAt);
