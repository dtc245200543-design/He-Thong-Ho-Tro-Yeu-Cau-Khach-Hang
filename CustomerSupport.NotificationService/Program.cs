using CustomerSupport.NotificationService.Hubs;
using CustomerSupport.NotificationService.Messaging;
using CustomerSupport.NotificationService.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace CustomerSupport.NotificationService;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddAuthentication();
        builder.Services.AddAuthorization();
        builder.Services.AddSignalR();
        builder.Services.AddSingleton<IUserIdProvider, GuidSignalRUserIdProvider>();
        builder.Services.AddSingleton<INotificationDispatcher, SignalRNotificationDispatcher>();
        builder.Services.AddSingleton<TicketChangedNotificationProcessor>();
        if (builder.Configuration.GetValue(
                "NotificationService:RunRabbitMqConsumer",
                defaultValue: true))
        {
            builder.Services.AddHostedService<RabbitMqTicketChangedConsumer>();
        }

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapHub<TicketNotificationsHub>("/hubs/ticket-notifications");
        await app.RunAsync();
    }
}
