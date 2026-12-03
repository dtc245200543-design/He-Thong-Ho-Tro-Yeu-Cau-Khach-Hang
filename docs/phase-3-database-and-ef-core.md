# Phase 3 - Database and EF Core

## Database design

This phase implements the PostgreSQL data model approved in Phase 1. The ERD is in [diagrams/phase-3-database-erd.mmd](diagrams/phase-3-database-erd.mmd).

| Table | Purpose |
| --- | --- |
| `users` | User identifiers referenced as submitters, assignees, and history actors. |
| `support_groups` | Support-group identifiers and names for assignment. |
| `tickets` | Request content, priority, status, assignment target, and timestamps. |
| `ticket_history` | Ticket creation, status, and assignment change snapshots. |

Primary and foreign keys use PostgreSQL `uuid`. Content and names use `text`; priority and status are bounded strings; timestamps use `timestamp with time zone` and are expected to be UTC. Priority values and change-type values remain strings because Phase 1 does not define enumerations for them. Ticket status is stored by its exact name and limited to `New`, `Assigned`, `InProgress`, and `Resolved`.

The ticket assignment constraint requires new tickets to have no assignee and non-new tickets to have exactly one user or group assignee. History's old/new assignee IDs are snapshots, not foreign keys; they preserve the identifiers recorded at the time of a change.

## EF Core

`SupportDbContext` and its entity configurations are in `CustomerSupport.SupportApi/Persistence`. The initial migration is generated in `CustomerSupport.SupportApi/Persistence/Migrations`.

The connection string is supplied through environment-backed .NET configuration:

```powershell
$env:ConnectionStrings__SupportDatabase = "Host=localhost;Port=5432;Database=customersupport;Username=<user>;Password=<secret>"
dotnet ef database update --project CustomerSupport.SupportApi
```

Do not commit credentials. The connection string is required when the Support API starts; EF tooling also uses this configuration when applying a migration.
