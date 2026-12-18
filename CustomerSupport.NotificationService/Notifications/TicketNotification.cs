namespace CustomerSupport.NotificationService.Notifications;

public sealed record TicketNotification(
    Guid TicketId,
    string Status,
    DateTimeOffset ChangedAt,
    IReadOnlyList<Guid> RecipientUserIds,
    Guid? AssignedGroupId);
