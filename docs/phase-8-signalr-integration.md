# Phase 8 - SignalR Integration

The Notification Service publishes processed ticket notifications from the `TicketChanged` SignalR Hub event at `/hubs/ticket-notifications`.

## Recipient routing

- User IDs are read only from the authenticated `ClaimTypes.NameIdentifier` claim and normalized as GUIDs. Clients cannot select another user by supplying an ID to a Hub method or query parameter.
- An authenticated connection may join support-group notification groups based on trusted `support_group` claims.
- The dispatcher sends the event to the ticket submitter, assigned employee (when present), and assigned support-group connections (when present).
- Anonymous connections and authenticated principals without a valid user ID are aborted. The application does not implement a login or identity provider; configure a trusted ASP.NET Core authentication scheme before exposing the Hub.

On disconnect, SignalR removes connection memberships. Dispatch errors are logged and surfaced to the RabbitMQ consumer, which requeues the event; this at-least-once delivery can result in repeated notifications if some recipients received the event before a failure.

## Hub URL and event

Use `/hubs/ticket-notifications` as the SignalR URL. The server sends `TicketChanged` with a `TicketNotification` payload containing ticket ID, new status, change time, deduplicated user recipients, and optional assigned group ID.

The RabbitMQ consumer can be disabled for Hub-only hosts/tests with `NotificationService__RunRabbitMqConsumer=false`; it is enabled by default.
