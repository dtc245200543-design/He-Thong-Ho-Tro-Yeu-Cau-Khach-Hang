namespace CustomerSupport.NotificationService.Notifications;

public sealed class LoggingNotificationDispatcher(
    ILogger<LoggingNotificationDispatcher> logger) : INotificationDispatcher
{
    public Task DispatchAsync(
        TicketNotification notification,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogInformation(
            "Processed ticket notification {TicketId} for users {RecipientUserIds}, assigned group {AssignedGroupId}, status {Status}.",
            notification.TicketId,
            notification.RecipientUserIds,
            notification.AssignedGroupId,
            notification.Status);
        return Task.CompletedTask;
    }
}
