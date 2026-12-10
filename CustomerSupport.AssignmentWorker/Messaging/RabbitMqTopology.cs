namespace CustomerSupport.AssignmentWorker.Messaging;

public static class RabbitMqTopology
{
    public const string Exchange = "support.events";
    public const string AssignmentQueue = "assignment.ticket-created";
    public const string NotificationQueue = "notification.ticket-changed";
    public const string TicketCreatedRoutingKey = "ticket.created";
    public const string TicketChangedRoutingKey = "ticket.changed";
}
