# Recommended implementation roadmap

- Date: 2026-12-04
- Based on [gap-analysis.md](gap-analysis.md). Gap ids (G-xx) refer to that document.
- Durations are rough estimates for one or two developers and follow the phase sizes in [approved-requirements.md](requirements/approved-requirements.md) (Phase 1 about 8 weeks, Phase 2 about 5 weeks). Re-estimate after Stage 0.
- Every stage follows the project workflow in `CLAUDE.md`: requirement, plan, approval, implementation, tests, review, docs. Items marked **(approval)** change packages, the schema or the runtime and need explicit sign-off first.

## Guiding principles

1. **Make data trustworthy before building on it.** Reports, dashboards and Claude answers are only as good as the sync. Fix correctness (G-04) before adding features.
2. **Security before exposure.** Nothing leaves localhost until authentication, roles and the audit log exist (G-02, G-21, G-23).
3. **One source of metric truth.** Every report, dashboard widget and MCP tool calls the same Application query services and `ChatMetrics` rules.
4. **Small, reversible steps.** Each item is one pull request with tests and, for schema work, a backward-compatible migration.

## Stage overview

```mermaid
flowchart LR
    S0[Stage 0<br/>Baseline and decisions<br/>~1 week] --> S1[Stage 1<br/>Data foundation<br/>~2 weeks]
    S1 --> S2[Stage 2<br/>Identity, roles, audit<br/>~2 weeks]
    S1 --> S3a[Stage 3<br/>Reports and dashboard<br/>~3 weeks]
    S2 --> S3a
    S1 --> S4[Stage 4<br/>Webhooks and operations<br/>~2 weeks]
    S3a --> R1{{Phase 1 go-live}}
    S4 --> R1
    S2 --> R1
    R1 --> S5[Stage 5<br/>MCP and Claude Q&A<br/>~5 weeks]
    U[[.NET 10 upgrade<br/>separate approved change]] -.before go-live.-> R1
```

Stages 3 and 4 can run in parallel once Stage 1 is done. Stage 3's endpoints need Stage 2's scoping before release.

---

## Stage 0: Baseline and decisions (about 1 week)

Goal: know exactly what exists, make the build and tests trustworthy, and settle the open decisions that change the design.

| # | Task | Gaps | Acceptance criteria |
|---|---|---|---|
| 0.1 | **Locate the proof-of-concept viewer** (check the `POC` folder and the original repository) and decide whether it is brought into this repository | G-01, G-18 | Written decision: import as-is, rebuild, or drop. Reply-from-platform in or out of scope. |
| 0.2 | Run `dotnet build -c Release` and `dotnet test` locally. Record the results. Fix only build-breaking analyzer issues. | G-20 | Release build green on a clean clone. Test results recorded. |
| 0.3 | Pin `ModelContextProtocol` to an exact version **(approval)** | G-20 | No floating versions. Restore is reproducible. |
| 0.4 | Commit or revert the local `CLAUDE.md` edit. Correct README statements that are not true. | G-25 | Docs describe the repository as it is. |
| 0.5 | Confirm decisions: identity provider (Entra ID?), UI technology, Unipile webhook verification mechanism, reporting time zone, whether Claude may read message text | G-02, G-06, G-08, G-21 | Decisions recorded as ADRs 0002 onward. |
| 0.6 | Schedule the **.NET 10 LTS upgrade** as its own change **(approval)**, after 1.2 | G-19 | Approved plan with target date before go-live. |

## Stage 1: Data foundation (about 2 weeks)

Goal: a reproducible schema and a sync that never loses, duplicates or misdates messages.

| # | Task | Gaps | Acceptance criteria |
|---|---|---|---|
| 1.1 | **Initial EF Core migration, committed and reviewed** **(approval)**. Change `setup-database.ps1` to apply, never to add. Change integration tests to `MigrateAsync`. | G-03 | `Persistence/Migrations/*_Initial.cs` in git. Reviewed SQL script attached to the PR. |
| 1.2 | **Real-database tests in CI** (Testcontainers **(approval)** or a CI PostgreSQL service). Database tests fail, not pass, when no database is available. | G-15 | CI runs `ChatStoreTests` against PostgreSQL. Removing the database makes CI red. |
| 1.3 | Unit tests reproducing S1, S2 and U1 (written first, failing) | G-04, G-15 | Tests exist and fail on current code. |
| 1.4 | Sync fixes: context per account, `ON CONFLICT DO NOTHING` inserts, per-chat backfill state **(approval: schema)**, skip invalid items, repeated-cursor guard, account pagination, advisory lock | G-04 | Tests from 1.3 pass. Killing the worker mid-run and restarting loses no messages (integration test with a fake Unipile). |
| 1.5 | `UnipileClient` contract tests with recorded JSON. Verify chat ordering and `timestamp` semantics against Unipile documentation. | G-04, G-15 | Documented contract. Tests for every mapped field and error status. |
| 1.6 | Options validation at startup. Sanitised Unipile error logging. Short error codes in `LastError`. | G-12 | Missing API key fails startup with a clear message. No response bodies in logs or database. |
| 1.7 | `SyncRuns` table and health checks (database, sync age per account) **(approval: schema)** | G-10, G-16 | `/health` reports degraded when any account's last sync is older than 2 hours. |

## Stage 2: Identity, roles and audit (about 2 weeks)

Goal: every request is authenticated, authorised and scoped; every view and export is logged.

| # | Task | Gaps | Acceptance criteria |
|---|---|---|---|
| 2.1 | Entra ID sign-in (OIDC) for Web. Fallback policy requires authentication. **(approval: package)** | G-02 | Anonymous calls to `/api/*` return 401. `/health` stays anonymous. |
| 2.2 | Roles Admin, Manager, Team lead and Employee as app roles, plus policies | G-02 | Role matrix documented and tested with `WebApplicationFactory`. |
| 2.3 | `Teams`, user-to-employee link, account-to-employee mapping (Admin endpoint or seed) **(approval: schema)** | G-05, G-16 | Reports group by employee. An employee sees only their own data, a manager their team's. |
| 2.4 | `AuditLog` table, plus a filter logging views and exports (who, what, when, scope, no message text) **(approval: schema)** | G-21, G-16 | Every report call produces an audit row. Integration test. |
| 2.5 | Web hardening: forwarded headers, HSTS/HTTPS, security headers, rate limiting, antiforgery, `ProblemDetails`, input validation | G-11, G-23 | Security headers present. Invalid date ranges return 400 `ProblemDetails`. |
| 2.6 | Split DI registration per host (least privilege) | G-17 | Architecture test: MCP cannot resolve `IChatStore` or `IUnipileClient`. |

## Stage 3: Reports and dashboard (about 3 weeks)

Goal: deliver requirement P1-04 on top of trustworthy, scoped data.

| # | Task | Gaps | Acceptance criteria |
|---|---|---|---|
| 3.1 | Reporting time zone option and `ReportingPeriod` helper. ADR for the metric change. | G-08 | IST boundary tests pass. Web and MCP agree. |
| 3.2 | Extend `ChatMetrics`: first-response time, unanswered (N days), awaiting our reply | G-07 | Unit tests per definition in `metric-definitions.md`. |
| 3.3 | Query services and endpoints: employee summary, customer activity, daily and weekly trend, follow-up list, chat messages (paged) | G-07 | Each endpoint scoped by role and covered by integration tests. |
| 3.4 | Move aggregation to SQL or a reporting view, and verify it equals `ChatMetrics` | G-09 | One-year report on seeded volume under an agreed latency target. |
| 3.5 | Dashboard UI plus conversation viewer (imported proof of concept re-pointed to the database API, or rebuilt), filters and click-through | G-01, G-07 | Manager can go from a summary to a full chat. Works only when signed in. |
| 3.6 | CSV export (Excel after package approval), audit-logged | G-07, G-21 | Export produces an audit row. Large exports stream. |
| 3.7 | (If in scope from 0.1) Reply from platform, restricted to the account owner, audit-logged | G-18 | Employee cannot send from another employee's account. |

## Stage 4: Webhooks and operations (about 2 weeks, parallel with Stage 3)

| # | Task | Gaps | Acceptance criteria |
|---|---|---|---|
| 4.1 | `POST /webhooks/unipile`: verified, writes to an inbox table, returns 2xx quickly. Worker processes the inbox idempotently. **(approval: schema)** | G-06 | Duplicate and out-of-order events produce no duplicates. Scheduled sync still reconciles. |
| 4.2 | OpenTelemetry metrics and traces, structured logs with run id, stale-sync alert | G-10 | Alert fires in staging when the worker is stopped for more than 2 hours. |
| 4.3 | Deployment: real migration step (idempotent script as `app_migrate`), explicit URLs, rollback folder, production workflow with approval | G-22 | Staging deploy applies migrations automatically. Documented rollback tested once. |
| 4.4 | Retention job (configurable, dry-run first) and deletion-on-request procedure | G-21 | Runs in staging. Deletions are audit-logged. Needs legal sign-off of the period. |
| 4.5 | Sync efficiency: attendees only for new chats, batched inserts, bounded parallelism | G-24 | Fewer Unipile calls per run, measured before and after. |

## Phase 1 go-live gate

- [ ] Stages 1-4 complete; .NET 10 upgrade done (G-19)
- [ ] Release build green, all tests green in CI including database tests
- [ ] Security review (`security-reviewer` agent and a human) with no open high findings
- [ ] Privacy policy and retention period signed off by HR and legal
- [ ] Backups configured and one restore tested
- [ ] Runbooks updated to match real alerts and health output

## Stage 5: MCP server and Claude Q&A (about 5 weeks, Phase 2)

| # | Task | Gaps | Acceptance criteria |
|---|---|---|---|
| 5.1 | Remaining read-only tools (compare employees, daily trend, customer activity, unanswered, awaiting reply, sync status) on the Stage 3 query services | G-13 | Each tool has a unit test and returns counts only by default. |
| 5.2 | HTTP transport with Entra ID authentication. Caller identity drives scoping. Confirm Claude custom-connector requirements first. | G-14 | Manager connects from Claude and sees only their team's data. |
| 5.3 | `McpQueryLog`: every question and tool call, without message text **(approval: schema)** | G-13, G-21 | Every call is logged. Admin can review. |
| 5.4 | Text-returning tools (conversation messages) behind `CanViewMessageText` and a configuration flag, after privacy approval | G-13, G-21 | Disabled by default. Enabled per approved role only. |
| 5.5 | Chat summaries and reply sentiment (P2-03, P2-04) stored with the chat or message, plus a backfill job | G-16 | Summaries regenerate when new messages arrive. Sentiment marked as indicative. |

---

## Recommended first implementation task

**Task 1.1 + 1.2: "Commit the initial EF Core migration and make database tests actually run in CI."** Do this immediately after the Stage 0 checks (0.1 locate the viewer, 0.2 Release build and test run).

Why this first:
- Every other gap that touches data (sync fixes, employee mapping, audit log, sync runs, webhooks, reports) needs a migration history. Today there is none, and the setup script would generate a different one on every machine.
- The sync fixes in G-04 are the highest business risk, but they cannot be fixed safely while the only database test silently passes. This task creates the safety net those fixes need.
- It is small (roughly 1-2 days), low risk, involves no feature work, and is fully reversible before anything is deployed.

Scope:
1. Generate `Initial` from the current model unchanged, apart from any reviewed decision on string lengths. Commit it with the generated SQL script for review.
2. Change `scripts/setup-database.ps1` so it only applies migrations.
3. Change `ChatStoreTests` to apply migrations and to fail when no database is configured. Run it against PostgreSQL in CI (service container or Testcontainers, whichever is approved).
4. Add one integration test for `ReportService` over seeded data, so the reporting path is covered before Stage 3 changes it.

Needs approval before starting: the initial schema (this is the first database schema change), and the test package or CI service choice.
