using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;

namespace CustomerSupport.NotificationService.Hubs;

public sealed class GuidSignalRUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        var userId = connection.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(userId, out var parsedUserId)
            ? parsedUserId.ToString("D")
            : null;
    }
}
