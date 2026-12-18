using Microsoft.AspNetCore.SignalR;

namespace CustomerSupport.NotificationService.Hubs;

public sealed class TicketNotificationsHub(
    ILogger<TicketNotificationsHub> logger) : Hub
{
    public const string SupportGroupClaimType = "support_group";

    public static string SupportGroupName(Guid supportGroupId) =>
        $"support-group:{supportGroupId:D}";

    public override async Task OnConnectedAsync()
    {
        if (Context.User?.Identity?.IsAuthenticated != true
            || !Guid.TryParse(Context.UserIdentifier, out _))
        {
            logger.LogWarning(
                "Aborting SignalR connection {ConnectionId} without an authenticated user ID.",
                Context.ConnectionId);
            Context.Abort();
            return;
        }

        var supportGroupIds = Context.User
            .FindAll(SupportGroupClaimType)
            .Select(claim => Guid.TryParse(claim.Value, out var groupId)
                ? (Guid?)groupId
                : null)
            .Where(groupId => groupId is not null)
            .Select(groupId => groupId!.Value)
            .Distinct();

        foreach (var supportGroupId in supportGroupIds)
        {
            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                SupportGroupName(supportGroupId));
        }

        logger.LogInformation(
            "SignalR user {UserId} connected with connection {ConnectionId}.",
            Context.UserIdentifier,
            Context.ConnectionId);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (exception is null)
        {
            logger.LogInformation(
                "SignalR connection {ConnectionId} disconnected.",
                Context.ConnectionId);
        }
        else
        {
            logger.LogWarning(
                exception,
                "SignalR connection {ConnectionId} disconnected with an error.",
                Context.ConnectionId);
        }

        await base.OnDisconnectedAsync(exception);
    }
}
