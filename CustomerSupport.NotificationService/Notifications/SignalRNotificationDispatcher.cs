using CustomerSupport.NotificationService.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace CustomerSupport.NotificationService.Notifications;

public sealed class SignalRNotificationDispatcher(
    IHubContext<TicketNotificationsHub> hubContext,
    ILogger<SignalRNotificationDispatcher> logger) : INotificationDispatcher
{
    public const string TicketChangedMethod = "TicketChanged";

    public async Task DispatchAsync(
        TicketNotification notification,
        CancellationToken cancellationToken)
    {
        var userDeliveries = notification.RecipientUserIds
            .Distinct()
            .Select(userId => hubContext.Clients
                .User(userId.ToString("D"))
                .SendAsync(
                    TicketChangedMethod,
                    notification,
                    cancellationToken));

        var deliveries = userDeliveries.ToList();
        if (notification.AssignedGroupId is { } supportGroupId)
        {
            deliveries.Add(hubContext.Clients
                .Group(TicketNotificationsHub.SupportGroupName(supportGroupId))
                .SendAsync(
                    TicketChangedMethod,
                    notification,
                    cancellationToken));
        }

        try
        {
            await Task.WhenAll(deliveries);
            logger.LogInformation(
                "Dispatched ticket notification {TicketId} to {UserRecipientCount} user recipients and support group {SupportGroupId}.",
                notification.TicketId,
                notification.RecipientUserIds.Distinct().Count(),
                notification.AssignedGroupId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "SignalR dispatch failed for ticket {TicketId}.",
                notification.TicketId);
            throw;
        }
    }
}
