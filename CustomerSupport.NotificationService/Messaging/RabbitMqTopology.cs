namespace CustomerSupport.NotificationService.Messaging;

public static class RabbitMqTopology
{
    public const string Exchange = "support.events";
    public const string NotificationQueue = "notification.ticket-changed";
    public const string TicketChangedRoutingKey = "ticket.changed";
}
