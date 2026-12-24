# Phase 10 - Docker Deployment

Docker Compose runs the client, Support API, Assignment Worker, Notification
Service, PostgreSQL, and RabbitMQ on a private bridge network. Services connect
using `database` and `rabbitmq`; the browser uses the client container as a
same-origin reverse proxy for `/api` and `/notifications`.

## Prepare secrets

Copy `.env.example` to `.env` and set unique values for
`POSTGRES_PASSWORD`, `RABBITMQ_DEFAULT_PASS`, and `JWT_SIGNING_KEY`. Use
URL-safe alphanumeric values for the database and RabbitMQ passwords because
they are interpolated into connection strings. The JWT signing key must contain
at least 32 UTF-8 bytes. Keep `.env` local; it is ignored by Git.

Example PowerShell generation for one random hexadecimal value:

```powershell
$bytes = New-Object byte[] 32
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
[BitConverter]::ToString($bytes).Replace("-", "").ToLowerInvariant()
```

Repeat with new random bytes for each secret.

## Start and verify

From the repository root:

```powershell
docker compose up --build -d
docker compose ps
docker compose logs -f support-api assignment-worker notification-service
```

Open the client at `http://localhost:8090`. PostgreSQL applies EF Core
migrations as the API starts. Compose waits for database and RabbitMQ health
before starting dependent services, then waits for API and Notification
Service health before starting the web client.

To stop and restart without removing persistent database/broker data:

```powershell
docker compose down
docker compose up -d
```

To remove containers and persistent volumes after testing:

```powershell
docker compose down --volumes
```

Ports and browser-facing API/SignalR paths can be overridden in `.env`. The
Support API and Notification Service are also published on ports 8091 and 8092
by default; PostgreSQL and RabbitMQ use 5435 and 5675, with the RabbitMQ
management UI on 15675.
