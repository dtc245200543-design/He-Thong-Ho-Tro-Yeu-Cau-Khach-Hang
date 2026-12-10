# Phase 5 - RabbitMQ Integration

The Support API publishes `TicketCreatedEvent` after the ticket and its initial history have been saved. It does not assign tickets or consume messages; assignment remains the responsibility of Phase 6.

## Broker topology

| Component | Name |
| --- | --- |
| Topic exchange | `support.events` |
| Assignment queue | `assignment.ticket-created` (durable) |
| Routing key / message type | `ticket.created` |

Messages are persistent JSON with `ticketId`, `submittedByUserId`, `content`, `priority`, `status`, and `createdAt`. The publisher declares the durable exchange, queue, and binding before publishing.

## Connection and delivery confirmation

Configure `ConnectionStrings__RabbitMq` in the environment with an AMQP or AMQPS URI. Do not commit credentials. For example:

```powershell
$env:ConnectionStrings__RabbitMq = "amqp://<user>:<password>@localhost:5672/%2f"
```

The publisher reuses a long-lived connection and channel, serializes access to the channel, publishes persistent messages as mandatory, and awaits RabbitMQ publisher confirms. A connection or publish failure is logged and returned as HTTP 503; the API does not claim that a message was accepted without broker confirmation. Subsequent requests reuse a healthy channel or establish a new connection after a connection failure. Consumer acknowledgements are not implemented in this phase; the Assignment Worker will acknowledge only after successful processing in Phase 6.

The ticket is committed to PostgreSQL before publication. If the broker is unavailable, the API returns 503 but the ticket remains persisted. Transactional outbox and automatic message retries are intentionally not introduced, consistent with the Phase 1 design.

## Verification

API tests use a recording publisher to verify the event contract and failure response. The live broker send/receive test runs when `ConnectionStrings__RabbitMq` is set, publishes to the configured assignment queue, and reads the event from a temporary bound queue. Run it only against a dedicated test broker; it is skipped otherwise.

```powershell
dotnet test CustomerSupport.sln --configuration Release
dotnet build CustomerSupport.sln --configuration Release
```
