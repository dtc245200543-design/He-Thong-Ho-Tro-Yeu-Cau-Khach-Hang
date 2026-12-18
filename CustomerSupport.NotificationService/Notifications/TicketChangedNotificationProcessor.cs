using CustomerSupport.Contracts.Events;

namespace CustomerSupport.NotificationService.Notifications;

public sealed class TicketChangedNotificationProcessor(
    INotificationDispatcher dispatcher)
{
    private static readonly HashSet<string> SupportedStatuses =
        ["New", "Assigned", "InProgress", "Resolved"];

    public async Task ProcessAsync(
        TicketChangedEvent ticketChanged,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ticketChanged);
        if (ticketChanged.TicketId == Guid.Empty
            || ticketChanged.SubmittedByUserId == Guid.Empty
            || !SupportedStatuses.Contains(ticketChanged.Status)
            || ticketChanged.ChangedAt == default
            || (ticketChanged.Status == "New"
                && (ticketChanged.AssignedUserId is not null
                    || ticketChanged.AssignedGroupId is not null))
            || (ticketChanged.Status != "New"
                && ((ticketChanged.AssignedUserId is null)
                    == (ticketChanged.AssignedGroupId is null)))
            || (ticketChanged.AssignedUserId is not null
                && ticketChanged.AssignedUserId == Guid.Empty)
            || (ticketChanged.AssignedGroupId is not null
                && ticketChanged.AssignedGroupId == Guid.Empty))
        {
            throw new InvalidTicketChangedEventException(
                "The ticket-changed event is missing required or supported values.");
        }

        var recipientUserIds = new HashSet<Guid> { ticketChanged.SubmittedByUserId };
        if (ticketChanged.AssignedUserId is { } assignedUserId)
        {
            recipientUserIds.Add(assignedUserId);
        }

        var notification = new TicketNotification(
            ticketChanged.TicketId,
            ticketChanged.Status,
            ticketChanged.ChangedAt,
            recipientUserIds.ToArray(),
            ticketChanged.AssignedGroupId);

        await dispatcher.DispatchAsync(notification, cancellationToken);
    }
}

public sealed class InvalidTicketChangedEventException(string message)
    : Exception(message);
