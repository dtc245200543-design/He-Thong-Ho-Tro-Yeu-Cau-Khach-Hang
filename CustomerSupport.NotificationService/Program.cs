using CustomerSupport.NotificationService.Messaging;
using CustomerSupport.NotificationService.Notifications;

namespace CustomerSupport.NotificationService;

public static class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddSingleton<INotificationDispatcher, LoggingNotificationDispatcher>();
        builder.Services.AddSingleton<TicketChangedNotificationProcessor>();
        builder.Services.AddHostedService<RabbitMqTicketChangedConsumer>();

        var app = builder.Build();
        await app.RunAsync();
    }
}
