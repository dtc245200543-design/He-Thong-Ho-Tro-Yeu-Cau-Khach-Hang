namespace CustomerSupport.NotificationService.Notifications;

public interface INotificationDispatcher
{
    Task DispatchAsync(
        TicketNotification notification,
        CancellationToken cancellationToken);
}
