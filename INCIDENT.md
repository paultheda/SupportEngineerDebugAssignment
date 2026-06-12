# Incident Summary

**Title:** Multiple customer-facing failures — 500 on task creation, slow list, UI duplicates
**Date:** 2026-06-12
**Severity:** P1

## Impact
- **Task creation:** ~35% of POST `/api/tasks` requests returned HTTP 500 — all users affected
- **Slow list:** List endpoint took 300–1800ms due to full table scan across 60,000 rows — degraded for all users, worst for high-limit requests
- **UI duplicates:** Every Refresh click appended duplicate rows — users saw tasks multiplied after each refresh
- No data loss across all three issues

## Detection
- Customer reports:
  - "I click Add and sometimes it just errors. If I try again a few seconds later it works."
  - "My task list takes a long time to load."
  - "After I refresh, some tasks show up twice."
- Confirmed via `artifacts/sample_api_log.txt` (500 stack trace) and `artifacts/sample_slow_list_log.txt` (high elapsedMs)
- UI duplicate bug reproduced manually — row count grew by 50 on every Refresh click

## Timeline (UTC)
- T+0 — Customer reports received
- T+10 — Reviewed `sample_api_log.txt`; identified `X-Client-Timestamp present=False` before crash
- T+20 — Traced to `DateTime.Parse(clientTimestamp)` called before validation in `TaskEndpoints.cs`
- T+30 — Identified `Math.random()` in `main.js` as root cause of intermittent empty header
- T+45 — Fix applied: `TryParse` with fallback, validation moved above parse, client always sends header
- T+50 — Reviewed `sample_slow_list_log.txt`; identified 300–1847ms response times
- T+60 — Traced to full table scan in `GET /api/tasks` — `ToListAsync()` called before any filter
- T+75 — Fix applied: pushed WHERE/ORDER BY/TAKE to SQLite; added composite index
- T+80 — Confirmed elapsedMs dropped from 300ms+ to 0–3ms in live logs
- T+85 — Reproduced UI duplicate bug — list grew by 50 rows on each Refresh click
- T+90 — Traced to `state.tasks.concat(items)` in `main.js` accumulating instead of replacing
- T+95 — Fix applied: changed to `state.tasks = items`; removed redundant client-side sort
- T+100 — All fixes verified; 6/6 tests passing

## Root cause
**Bug 1:** `DateTime.Parse(clientTimestamp)` was called before input validation with no guard for empty input. The UI sent an empty header ~35% of the time via `Math.random()`. `DateTime.Parse("")` throws `FormatException` → HTTP 500.

**Bug 2:** `GET /api/tasks` called `ToListAsync()` with no WHERE clause, loading all 60,000 rows into C# memory before filtering. Performance scaled with total table size, not per-user record count.

**Bug 3:** `state.tasks.concat(items)` in `main.js` accumulated fetched items on every Refresh instead of replacing the list. The API was returning correct data every time — the bug was entirely in how the UI handled the response.

## Mitigation / resolution
- Replaced `DateTime.Parse` with `DateTime.TryParse` falling back to `DateTime.UtcNow`
- Moved input validation above the parse; removed `Math.random()` from client
- Pushed WHERE, ORDER BY DESC, and TAKE into EF LINQ query
- Added composite index `IX_Tasks_UserId_CreatedAt` on `(UserId, CreatedAt)`
- Changed `state.tasks.concat(items)` to `state.tasks = items` in `main.js`

## Verification
- `dotnet test` passes 6/6 including regression tests for missing/empty header
- `POST /api/tasks` without header returns 201
- `ListTasks elapsedMs` dropped from 300–1847ms to 0–3ms (confirmed in live logs)
- Clicking Refresh 5+ times — row count stays constant at 50, no duplicates

## Follow-ups / action items
- [ ] Add monitoring/alerting on 5xx error rate for `POST /api/tasks`
- [ ] Add latency alert when `GET /api/tasks` p95 exceeds 500ms
- [ ] Replace `EnsureCreated` with EF Core Migrations so index can be applied to existing production databases safely
- [ ] See TICKET.md for primary follow-up ticket