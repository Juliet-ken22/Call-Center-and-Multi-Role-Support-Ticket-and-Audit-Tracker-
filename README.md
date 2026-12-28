# Call Center Support Ticket & Audit Tracker
ASP.NET Core (.NET 10) Web API, Blazor WebAssembly, EF Core and SQL Server.

## Setup
Requires the .NET 10 SDK and SQL Server. Run from the repository root (PowerShell):

```powershell
dotnet tool install --global dotnet-ef --version "10.0.*"
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost;Database=SupportTrackerDb;Trusted_Connection=True;TrustServerCertificate=True;" --project src/SupportTracker.Api
dotnet user-secrets set "Jwt:Key" "<random string, 32+ characters>" --project src/SupportTracker.Api
dotnet user-secrets set "Seed:Password" "Dev-Only#2026" --project src/SupportTracker.Api
dotnet ef database update --project src/SupportTracker.Infrastructure --startup-project src/SupportTracker.Api
```

Run each in its own terminal:

```powershell
dotnet run --project src/SupportTracker.Api
dotnet run --project src/SupportTracker.Web --urls http://localhost:5200
```

- App: http://localhost:5200
- Swagger: http://localhost:5128/swagger
- Health: http://localhost:5128/health

Settings can also be environment variables, e.g. `ConnectionStrings__Default`, `Jwt__Key`, `Seed__Password`. `Sla:IntervalMinutes` defaults to 1.

## Test accounts (LOCAL DEVELOPMENT ONLY)
Password: `Dev-Only#2026`

- admin@test.local (Admin)
- agent1@test.local, agent2@test.local (Agent)
- customer1@test.local, customer2@test.local (Customer)

## Migrations and rollback
Apply with `dotnet ef database update` (options as above). To roll back, add the target migration name, e.g. `dotnet ef database update AddAuditLog ...`. Use `0` to undo all. Back up first, as rollback can delete data.

## Architecture
- Core: entities and workflow rules. Infrastructure: EF Core. Api: controllers and SLA background service. Web: Blazor UI.
- Ticket rules live in TicketService; controllers handle HTTP. Smaller read and note endpoints use the DbContext directly.
- Roles are enforced on the server. Ticket changes and audit records are saved together.
- A row version prevents conflicting ticket updates.

## Assumptions
- Workflow: Open, In Progress, Escalated, Resolved, Closed. Resolved can return to In Progress. Only an Admin can reopen Closed.
- SLA deadlines from creation: Critical 1h, High 4h, Medium 8h, Low 24h. A warning is logged 30 minutes before.

## Improvements for high availability
- Move business logic into services and add integration tests.
- Run the SLA job on only one instance at a time.
- Persist login sessions safely, with refresh tokens.
- Add rate limiting, central logging, a secrets vault, backups and Docker.