# Phase 9 - Client Web App

The customer client is a Vite/TypeScript single-page application in
`CustomerSupport.ClientWebApp`. It uses the Support API for account registration,
login, ticket creation, ticket lists, and ticket details. Ticket status and
assignment information come from the API; the client does not use sample data.

## Run locally

1. Start PostgreSQL and RabbitMQ and configure the Support API and Assignment
   Worker connection strings.
2. Set `Authentication__SigningKey` in the environment to a random secret of at
   least 32 UTF-8 bytes. The API and Notification Service must use the same key.
3. Run the API on `http://localhost:5000` and Notification Service on
   `http://localhost:5001`.
4. In `CustomerSupport.ClientWebApp`, copy `.env.example` to `.env`, install
   dependencies with `npm install`, then run `npm run dev`.

Vite proxies `/api` to the Support API and `/notifications` to the Notification
Service. Override `SUPPORT_API_PROXY_TARGET` and
`NOTIFICATION_SERVICE_PROXY_TARGET` when local ports differ. The browser-facing
API and SignalR paths can be configured using `VITE_SUPPORT_API_URL` and
`VITE_SIGNALR_URL`.

## Customer accounts and real-time updates

Customers register with an email and a password of at least 12 characters.
Passwords are stored using ASP.NET Core's password hasher. The API issues
eight-hour JWTs; the Notification Service validates those tokens and requires
an authenticated GUID user ID for the SignalR hub. Set the same
`Authentication__SigningKey`, issuer, and audience in both services. Do not
commit signing keys.

The client shows a clear API error when requests fail and retries an unavailable
SignalR connection, while displaying its connection state. Ticket updates are
received through the `TicketChanged` event and refresh the list and open detail.
