# Follow-up Ticket

**Title:** Add observability and a safe migration path for schema changes
**Priority:** P2
**Owner:** Backend / Platform team

## Description
During this incident we fixed three production bugs — intermittent 500s on task creation, a full table scan on the list endpoint, and UI duplicates on refresh. The immediate fixes are in place and tests pass, but two operational gaps remain that increase the risk of a repeat or a missed regression:

1. **No alerting on 5xx errors or slow responses.** All three bugs were detected by customers, not by monitoring. We had no error rate alert and no latency alert to catch degradation before users noticed.

2. **The new database index cannot be safely applied to an existing production database.** The app uses `EnsureCreated` which only runs on a fresh database. The composite index `IX_Tasks_UserId_CreatedAt` added to `AppDbContext` will not be applied to any existing `app.db` without manual intervention or a migration framework.

## Acceptance criteria
- [ ] An alert fires when `POST /api/tasks` 5xx error rate exceeds 1% over a 5-minute window
- [ ] An alert fires when `GET /api/tasks` p95 latency exceeds 500ms over a 5-minute window
- [ ] The project is moved from `EnsureCreated` to EF Core Migrations (`dotnet ef migrations add InitialCreate`)
- [ ] The `IX_Tasks_UserId_CreatedAt` index is captured in the initial migration
- [ ] Existing databases can be updated by running `dotnet ef database update` without data loss
- [ ] `dotnet test` continues to pass after migration changes

## Notes / context

**Relevant code:**
- `src/SupportEngineerChallenge.Api/Program.cs` line 28 — `db.Database.EnsureCreated()` should be replaced with `db.Database.Migrate()`
- `src/SupportEngineerChallenge.Api/Data/AppDbContext.cs` — index declaration that currently only applies to fresh databases
- `src/SupportEngineerChallenge.Api/Endpoints/TaskEndpoints.cs` — both endpoints need latency and error instrumentation

**Manual workaround until migrations are in place:**
For any existing production database, apply the index manually:
```sql
CREATE INDEX IF NOT EXISTS "IX_Tasks_UserId_CreatedAt"
ON "Tasks" ("UserId", "CreatedAt");