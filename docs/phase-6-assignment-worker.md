# Phase 6 - Assignment Worker

The Worker consumes `ticket.created` messages, assigns eligible tickets to the default support group, records the change in PostgreSQL, and publishes `ticket.changed`.

## Assignment and persistence

- The default group is **Nhóm hỗ trợ chung**. The Worker reuses it when present and creates it when missing.
- Only tickets still in `New` with no assignment are changed to `Assigned`.
- The ticket update and `AssignedByWorker` history row are saved together. The status column is used as an EF Core concurrency token so concurrent deliveries cannot create duplicate assignments.
- Re-delivered messages do not add another assignment history row. If the previous database update succeeded but publishing `ticket.changed` failed, the Worker retries publication when RabbitMQ redelivers the original message.
- The Worker maps the existing `users`, `tickets`, `support_groups`, and `ticket_history` tables. Apply the existing Support API database migration before starting it; the Worker does not run schema migrations automatically.

## RabbitMQ and failure handling

The Worker consumes durable queue `assignment.ticket-created`, bound to the `support.events` topic exchange with routing key `ticket.created`. It publishes persistent, publisher-confirmed `ticket.changed` messages to durable queue `notification.ticket-changed`, bound with routing key `ticket.changed`.

Messages are acknowledged after the database work and change-event publish succeed. Invalid messages and messages for missing tickets are rejected without requeue. Transient processing or broker failures are logged and requeued after a short delay. The approved design does not include a dead-letter queue or transactional outbox; a `ticket.changed` message can therefore be published again if acknowledgement of the original message is lost.

## Configuration and running

Set these environment variables without committing credentials:

```powershell
$env:ConnectionStrings__SupportDatabase = "<PostgreSQL connection string>"
$env:ConnectionStrings__RabbitMq = "amqp://<user>:<password>@<host>:5672/%2f"
dotnet run --project CustomerSupport.AssignmentWorker
```

The Worker requires the Phase 3 PostgreSQL schema to exist and retries RabbitMQ connection failures while the host is running.

## Verification

The processor tests cover assignment, history, duplicate delivery, retry after a publish failure, and invalid or unknown tickets:

```powershell
dotnet test CustomerSupport.sln --configuration Release
dotnet build CustomerSupport.sln --configuration Release
```

The PostgreSQL/RabbitMQ end-to-end test is skipped unless both `ConnectionStrings__AssignmentIntegrationTestDatabase` and `ConnectionStrings__AssignmentIntegrationTestRabbitMq` point to dedicated test resources. The test applies the existing migration and creates and removes its test user and ticket; the default group can remain in the test database.
