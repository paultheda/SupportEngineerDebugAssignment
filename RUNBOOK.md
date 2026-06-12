# Runbook — SupportEngineerChallenge

> Update this file as part of the exercise.

## Service overview
- **Service:** SupportEngineerChallenge.Api
- **Purpose:** Minimal task tracker (create + list tasks)
- **Data store:** SQLite (`app.db` in the API working directory)

## Common commands

**Run locally**
```bash
cd src/SupportEngineerChallenge.Api
dotnet run
```

**Run tests**
```bash
dotnet test
```

## Key endpoints
- `GET /api/tasks?userId={id}&limit={n}`
- `POST /api/tasks`

## Using log artifacts

- **Create-task 500:** Inspect `artifacts/sample_api_log.txt` (or production logs). Look for the `CreateTask request` line — `X-Client-Timestamp present=False` or `length=0` indicates missing/invalid header. The stack trace shows `FormatException` at `DateTime.Parse`.
- **Slow list:** Look for `ListTasks completed` lines with high `elapsedMs` (e.g. `artifacts/sample_slow_list_log.txt`). Correlate `userId` and `limit` with slow requests.

## Troubleshooting checklist (starter)

### "Create task fails with 500"
- Check API logs for `CreateTask request` lines
- Look for `X-Client-Timestamp present=False` or `length=0` — this confirms the header was missing or empty
- The stack trace will show `FormatException` at `DateTime.Parse` in `TaskEndpoints.cs`
- **Root cause:** `DateTime.Parse` was called before input validation with no guard for empty input
- **Fix:** Replaced `DateTime.Parse` with `DateTime.TryParse` with a `DateTime.UtcNow` fallback; moved validation above the parse; removed `Math.random()` from client so header is always sent
- **Verify:** `dotnet test` passes 4/4; `POST /api/tasks` without the header returns 201 not 500
- **Rollback:** Revert `TaskEndpoints.cs` and `main.js` to previous version

### "Tasks list is slow"
- Check logs for `ListTasks completed` lines with high `elapsedMs` (300ms+ is a red flag for a simple list)
- Correlate with total table size — slowness affects all users equally if it's a full table scan
- Before the fix, the endpoint loaded ALL rows into memory before filtering — confirmed by no WHERE clause in the SQL log
- **Root cause:** `ToListAsync()` was called with no filter, loading every row into C# memory before applying WHERE/ORDER BY/TAKE
- **Fix:** Pushed WHERE, ORDER BY DESC, and TAKE into the EF LINQ query so SQLite does the work; added composite index `IX_Tasks_UserId_CreatedAt` on `(UserId, CreatedAt)`
- **Index note:** Index only applies to fresh databases with `EnsureCreated` — for existing production databases run: `CREATE INDEX IF NOT EXISTS "IX_Tasks_UserId_CreatedAt" ON "Tasks" ("UserId", "CreatedAt");`
- **Verify:** `elapsedMs` drops from 300ms+ to under 10ms; `dotnet test` passes 6/6
- **Rollback:** Revert query change in `TaskEndpoints.cs`; drop index if needed

### "Duplicates / wrong order after refresh"
- Reproduce by clicking Refresh multiple times — row count grows by 50 on each click
- This is a pure frontend bug — the API response is correct every time
- **Root cause:** `state.tasks.concat(items)` in `main.js` accumulated results on every refresh instead of replacing them
- **Fix:** Changed to `state.tasks = items` — replace instead of accumulate; removed client-side sort since API already returns newest first
- **Verify:** Click Refresh 5+ times — row count stays constant at 50; newest task appears at top
- **Rollback:** Revert `main.js` to previous version

## Verification steps (starter)
- Create tasks from UI and via Swagger.
- Refresh tasks repeatedly; confirm no duplicates and ordering is correct.
- Validate list endpoint returns only requested user's tasks.

## Rollback / mitigation ideas (starter)
- Roll back to last known good version.
- Temporarily disable problematic client behavior (feature flag / UI change).
- Add guardrails (e.g. input validation, error handling) to prevent unhandled exceptions.

## Known issues (fixed)

### Test infrastructure
- `Microsoft.NET.Test.Sdk` was missing from the test project `.csproj` — added via `dotnet add package Microsoft.NET.Test.Sdk`
- `using Xunit;` was missing from `TaskApiTests.cs` — added manually
- **Verification:** `dotnet test` now compiles and passes 6/6 tests
