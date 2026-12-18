# Phase 7 - Notification Service

The Notification Service consumes `ticket.changed` events from RabbitMQ and converts each valid event into a notification for the ticket submitter and, when present, the assigned employee. The assigned group ID is retained as a recipient target for group notifications.

## RabbitMQ

The service consumes durable queue `notification.ticket-changed`, bound to the `support.events` topic exchange with routing key `ticket.changed`. It declares the existing Phase 5/6 topology and uses manual acknowledgements:

- Acknowledge after the notification dispatcher completes.
- Reject malformed or invalid events without requeue.
- Log and requeue transient processing failures after a short delay.
- Reconnect after RabbitMQ connection loss.

Configure `ConnectionStrings__RabbitMq` with an AMQP or AMQPS URI through the environment. Do not commit credentials.

## Notification handling

The processor validates the event contract and creates a `TicketNotification` with deduplicated user recipients and the assigned group target. This phase registers a logging dispatcher so the consume/notification processing path is observable and testable. Delivery to connected clients is intentionally implemented in Phase 8 through SignalR.

## Run and verify

```powershell
$env:ConnectionStrings__RabbitMq = "amqp://<user>:<password>@<host>:5672/%2f"
dotnet run --project CustomerSupport.NotificationService
dotnet test CustomerSupport.sln --configuration Release
dotnet build CustomerSupport.sln --configuration Release
```
