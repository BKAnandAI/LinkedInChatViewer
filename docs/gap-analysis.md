# Gap analysis: current state vs target architecture

- Date: 2026-12-04
- Inputs: [current-state-analysis.md](current-state-analysis.md), [current-architecture.md](current-architecture.md), [requirements/approved-requirements.md](requirements/approved-requirements.md) (DRAFT), [requirements/metric-definitions.md](requirements/metric-definitions.md)

## Progress since this analysis (2026-12-15, Milestone A)

| Gap | Status |
|---|---|
| G-01 | **Addressed by rebuild.** The viewer and analytics page were rebuilt in `wwwroot` (ADR 0002). Not exposed beyond localhost until G-02. |
| G-03 | **Partly done.** `Initial` migration committed, with the reviewed SQL in `docs/database/initial-migration.sql`. The setup script only applies migrations. The integration test uses `MigrateAsync`. The deploy migration step is still a stub. |
| G-11 | **Partly done.** `ProblemDetails` with an exception handler, and validation on the new endpoints. |
| G-12 | **Partly done.** Unipile and Azure OpenAI errors no longer carry response bodies. Unipile is checked for configuration when first used. User-secrets ids added for Web and Worker. |
| G-18 | **Done for localhost.** Sending is implemented, with no retries on POST. Owner restriction and audit logging still depend on G-02 and G-21. |
| G-20 | **Partly done.** The Release build is green (analyzer errors fixed). The MCP SDK is still a floating version. |
| G-23 | **Partly done.** CSP, nosniff, frame and referrer headers added. HTTPS, HSTS, forwarded headers and rate limits are still open. |
| G-26 | **Decided.** Keyword is a display filter that can be configured. Summaries use Azure OpenAI. Privacy approval is still required. |

## Priority scale

| Priority | Meaning |
|---|---|
| **P0 Critical** | Blocks any real use: security exposure, data loss or corruption, or nothing can be built on top until it is fixed |
| **P1 High** | Required for Phase 1 go-live (database, sync, reports, login and roles) |
| **P2 Medium** | Required for Phase 2 (MCP and Claude Q&A), or needed once volume or users grow |
| **P3 Low** | Quality improvement, can be scheduled opportunistically |

## Target architecture coverage

| Target capability | Current state | Coverage | Gaps |
|---|---|---|---|
| ASP.NET Core Web application | Web API host with one endpoint and `/health`. No UI. | Partial | G-01, G-07, G-11 |
| Clean Architecture | Correct layering, enforced by tests | **Largely met** | G-17 |
| PostgreSQL database | Npgsql provider, roles scripted | Partial | G-03, G-16 |
| Entity Framework Core | `AppDbContext`, 4 entities, indexes. No migrations. | Partial | G-03 |
| Background worker for sync | `SyncWorker` + `SyncService`, incremental and idempotent by key | Partial (correctness defects) | G-04, G-10 |
| Unipile API | Read-only REST client with resilience | Partial | G-04, G-12, G-18 |
| Unipile webhooks | None | **Missing** | G-06 |
| Employee and Manager authentication | None | **Missing** | G-02 |
| Role-based authorization | None | **Missing** | G-02, G-05 |
| Conversation reporting dashboard | One JSON report, account-level, UTC | Minimal | G-05, G-07, G-08, G-09 |
| Read-only MCP server for manager Q&A | stdio server with one tool. Read-only only through the database role. | Minimal | G-13, G-14 |
| Cross-cutting: platform support, tests, ops, privacy | .NET 8 out of support. Thin tests. No observability or audit. | Weak | G-10, G-15, G-16, G-19, G-20, G-21 |

## Summary of gaps

| ID | Gap | Priority |
|---|---|---|
| G-01 | Proof-of-concept conversation viewer (UI) not in repository | **P0** (decision needed) |
| G-02 | No authentication, roles or data scoping | **P0** |
| G-03 | No committed EF Core migrations; deploy migration step is a stub | **P0** |
| G-04 | Sync data-integrity and robustness defects | **P0** |
| G-05 | Employee to LinkedIn account mapping missing | P1 |
| G-06 | Unipile webhooks not implemented | P1 |
| G-07 | Reporting dashboard and report endpoints incomplete | P1 |
| G-08 | Metric period time zone does not match the specification | P1 |
| G-09 | Report aggregation done in memory | P2 (P1 at volume) |
| G-10 | No observability: health, sync history, metrics, alerting | P1 |
| G-11 | No global error handling or input validation | P2 |
| G-12 | Configuration and secret-handling weaknesses | P1 |
| G-13 | MCP server has 1 of 9 required tools, no role limits, no question log | P2 |
| G-14 | MCP remote transport and authentication for Claude custom connector | P2 |
| G-15 | Test coverage and CI database testing | **P1** |
| G-16 | Data model incomplete (customers, audit, sync runs, attachments, retention) | P1 |
| G-17 | Hosts receive more capability than they need | P2 |
| G-18 | Reply and send capability absent | P2 (decision needed) |
| G-19 | .NET 8 / EF Core 8 out of support | **P1** |
| G-20 | Dependency hygiene: floating prerelease MCP SDK, unverified Release build | P1 |
| G-21 | Privacy controls: audit log, retention, deletion, message-text access | P1 |
| G-22 | Deployment pipeline incomplete | P2 |
| G-23 | Web hardening: HTTPS, forwarded headers, security headers, rate limits | P1 |
| G-24 | Sync throughput and Unipile call efficiency | P3 |
| G-25 | Documentation drift | P3 |
| G-26 | POC features outside the approved requirements (keyword filter, Azure OpenAI summary) | P1 (decision needed) |

---

## Detailed gaps

### G-01: Proof-of-concept conversation viewer not in repository (P0, decision needed)
- **Update 2026-12-15:** The team confirmed the POC's feature list. It is recorded in [poc-baseline.md](poc-baseline.md), and the POC source is confirmed to live outside this repository.
- **Description:** The brief and the locally edited `CLAUDE.md` describe current functionality: display conversations, view sent and received messages, search, load older messages, reply and auto-refresh. None of this exists in the working tree or in git history. The README says it is "kept in `wwwroot/`", but there is no `wwwroot/`. A sibling `POC` folder outside the repository was not inspected and may hold it.
- **Business impact:** Managers have no way to read conversations, which is the core promise ("customer problems visible"). There is a risk that the team plans on top of functionality that does not exist, or that the original code is lost.
- **Technical impact:** The "do not break existing functionality" rule cannot be checked against code that is absent. The UI technology (static JS, Razor, Blazor) is unknown, and that drives authentication design (cookie vs bearer).
- **Recommended solution:**
  1. Locate the proof-of-concept source and confirm it is the reference implementation.
  2. Commit it unchanged under `src/LinkedInChat.Web/wwwroot/` (or as a separate project) so it is versioned. Do not expose it publicly until G-02 is done.
  3. Re-point its data access from live Unipile calls to the database-backed API (G-07) in a later step, keeping live Unipile only for "load older" until backfill (G-04) is reliable.
  4. Correct the README and `CLAUDE.md` to match what exists.

### G-02: No authentication, roles or data scoping (P0)
- **Description:** No sign-in, no `[Authorize]`, no roles. `/api/reports/employee-summary` returns every account's figures to any caller. Requirement P1-05 asks for company sign-in and the roles Admin, Manager, Team lead and Employee, where employees see their own data and managers see their team's.
- **Business impact:** Employee performance data and, later, customer conversations would be exposed. This breaches the draft privacy policy. It blocks any deployment beyond localhost.
- **Technical impact:** Every endpoint, report query and MCP tool must become identity-aware. Data scoping (team and employee filters) changes report query shapes, so it is cheaper to add before more endpoints exist.
- **Recommended solution:**
  - Company sign-in with Microsoft Entra ID through OpenID Connect (Microsoft.Identity.Web). Assumption: the company uses Microsoft 365 or Azure, as the Azure infrastructure suggests. **Verify.**
  - Entra app roles mapped to the four roles. Authorization policies such as `CanViewAllTeams` and `CanViewMessageText`.
  - Fallback policy that requires authentication on every endpoint except `/health` and the webhook (G-06).
  - A `User -> Employee` link and a team hierarchy (G-05, G-16).
  - Apply scoping in Application through an `ICurrentUser` abstraction. Add integration tests per role.

### G-03: No committed EF Core migrations; deploy migration step is a stub (P0)
- **Description:** `Persistence/Migrations` does not exist. `setup-database.ps1` generates `Initial` on whichever machine runs it. The deploy workflow's migration step only echoes a message. The integration test uses `EnsureCreated`.
- **Business impact:** Environments can drift, upgrades cannot be repeated safely, and rollbacks are guesswork. Every feature that touches data is blocked.
- **Technical impact:** Each developer gets a differently generated `Initial`. Later migrations cannot be applied consistently. `EnsureCreated` hides migration errors from tests.
- **Recommended solution:** Generate the initial migration once and review the SQL (`dotnet ef migrations script`). Add explicit string lengths where appropriate and commit it. Change the setup script to apply migrations only, never to add them. In the pipeline, apply an idempotent script or a migrations bundle as `app_migrate`. Change integration tests to `Database.MigrateAsync()`. All of this needs approval, because it creates the first schema.

### G-04: Sync data-integrity and robustness defects (P0)
- **Description:**
  - S1: a chat partially synced before a failure is never backfilled, because paging stops at the first page with nothing new.
  - S2: one `DbContext` is shared by the whole run, so one failed `SaveChanges` poisons every later account, including the error handler itself.
  - S3: check-then-insert is not concurrency safe.
  - U1: a missing timestamp becomes "now".
  - U3: one malformed item fails a whole account.
  - U4: no guard against a repeating cursor.
  - Accounts beyond 100 are ignored.
  - S4: the chat stop condition depends on unverified Unipile ordering.
- **Business impact:** Missing or misdated messages produce wrong response rates and missed follow-ups, and nobody can see it. One bad record can stop the sync for every employee.
- **Technical impact:** Webhooks (G-06) and multiple workers cannot be added safely until writes are idempotent at the database level.
- **Recommended solution:**
  - Track per-chat sync state (`OldestSyncedCursor` or `BackfillCompleted`, `NewestMessageAt`). Separate "catch up new messages" from "continue backfill".
  - Use a fresh DI scope and context per account (or per chat), or `ChangeTracker.Clear()` after each failure.
  - Insert messages with `INSERT ... ON CONFLICT ("Id") DO NOTHING` (raw SQL or a bulk extension, behind `IChatStore`).
  - Skip and count items with no id or timestamp instead of inventing values.
  - Paginate accounts. Abort a loop when a cursor repeats.
  - Use a PostgreSQL advisory lock so only one sync runs at a time.
  - Verify the ordering and timestamp semantics against Unipile documentation and add a contract test using recorded responses.
  - Write a unit test for each defect first.

### G-05: Employee to LinkedIn account mapping missing (P1)
- **Description:** `Employee` exists but is never populated. `LinkedInAccount.EmployeeId` is never set. Reports group by account display name and label it "Employee".
- **Business impact:** One person with two accounts appears twice. Team views and employee self-service are impossible. Results cannot be matched to HR records.
- **Technical impact:** Authorization scoping (G-02) and team reports depend on this relationship.
- **Recommended solution:** Add `Team` (or a manager hierarchy) and a link from `Employee` to the identity user's object id. Provide an Admin screen or seed script to map accounts to employees. Group reports by employee, with unmapped accounts shown separately.

### G-06: Unipile webhooks not implemented (P1)
- **Description:** Only polling every 30-60 minutes. The target includes webhooks for near real-time messages, with polling kept as a safety net (see [sync-architecture.md](architecture/sync-architecture.md)).
- **Business impact:** Dashboards and "awaiting our reply" lists can be up to an hour stale. Auto-refresh in the UI is pointless without fresh data.
- **Technical impact:** Requires a public HTTPS endpoint, request verification, idempotent writes (G-04) and fast acknowledgement with asynchronous processing.
- **Recommended solution:** Add `POST /webhooks/unipile` in Web, excluded from user authentication but verified by shared secret or signature (check which mechanism Unipile offers). Persist the raw event to an inbox table and return 2xx immediately. The Worker then processes the inbox through the same idempotent store. Keep scheduled sync as reconciliation. Register webhooks per environment through configuration.

### G-07: Reporting dashboard and report endpoints incomplete (P1)
- **Description:** Requirement P1-04 asks for an employee summary, customer-wise activity, daily and weekly trend, a follow-up list (unanswered, awaiting reply), filters, Excel/CSV export and click-through to the full chat. Only a JSON employee summary exists. There is no dashboard UI.
- **Business impact:** The main Phase 1 deliverable for managers is largely missing.
- **Technical impact:** New read models, query endpoints and a UI. "Unanswered" and "awaiting our reply" need efficient last-message queries per chat.
- **Recommended solution:** Add Application query services, one per report, using the metric rules from `ChatMetrics` (extend it with first-response time, unanswered and awaiting reply). Expose REST endpoints with paging, filters and scoping. Build the dashboard (Razor Pages or Blazor Server keeps the stack .NET-only and suits cookie auth). Generate CSV directly; for Excel, add a library such as ClosedXML **after package approval**. Audit-log every export (G-21).

### G-08: Metric period time zone does not match the specification (P1)
- **Description:** The specification uses a configured zone (default Asia/Kolkata). The controller and MCP tool compute periods in UTC.
- **Business impact:** Messages sent between 00:00 and 05:30 IST land in the previous day or month, so daily and monthly figures disagree with what employees experienced.
- **Technical impact:** Small change, but it must be consistent across Web, MCP and any SQL aggregation.
- **Recommended solution:** Add a `Reporting:TimeZone` option and a `ReportingPeriod` helper in Application that converts local period boundaries to UTC instants. Cover it with unit tests, including DST zones even though IST has none. Record the decision in an ADR, as the metric document requires.

### G-09: Report aggregation done in memory (P2, P1 at volume)
- **Description:** `ReportService` loads every message entity in the period, including text, and aggregates in C#.
- **Business impact:** Reports slow down and memory use rises as history grows. Monthly and yearly reports may time out.
- **Technical impact:** Linear memory and transfer cost. Message text crosses the wire for count-only reports.
- **Recommended solution:** First, project only `ChatId`, `IsSender` and `SentAt`. Then move the per-chat first-outbound and first-reply computation into SQL (window functions or a reporting view readable by `report_ro`), keeping `ChatMetrics` as the reference implementation and verifying equivalence with tests. Add a `DailyEmployeeStats` table only if measurements show a need.

### G-10: No observability (P1)
- **Description:** `/health` is static. There is no sync-run history, no metrics, no tracing, no log sink and no stale-sync alert, although the runbook assumes one.
- **Business impact:** Silent sync failures produce stale reports that managers trust. Incidents are found by users, not operators.
- **Technical impact:** Hard to diagnose Unipile rate limiting, slow queries or worker crashes.
- **Recommended solution:**
  - ASP.NET Core health checks: database connectivity, plus last successful sync age per account (degraded after 2 hours).
  - A `SyncRuns` table recording start, end, counts and errors.
  - OpenTelemetry metrics and traces (HTTP client, EF Core, custom sync counters) exported to Azure Monitor or another approved backend.
  - Structured logs with a run id.
  - An alert rule on sync age.

### G-11: No global error handling or input validation (P2)
- **Description:** No exception-handling middleware or `ProblemDetails`. No validation of `from`/`to` (order, maximum range). MCP date parsing throws on bad input.
- **Business impact:** Confusing errors, and possible information leakage in production.
- **Technical impact:** Inconsistent error contracts for UI and API clients.
- **Recommended solution:** `AddProblemDetails()` with `UseExceptionHandler()` and status-code pages. Validate request models (data annotations or FluentValidation after approval). Enforce a maximum date range. In MCP, use `TryParseExact` and return an explanatory tool error.

### G-12: Configuration and secret-handling weaknesses (P1)
- **Description:**
  - Options are not validated at startup.
  - Full Unipile response bodies are logged and stored in `Accounts.LastError`.
  - The MCP host is configured with Unipile settings it does not need.
  - Setup scripts put passwords in SQL text and command lines, and echo the API key on input.
  - No Key Vault configuration provider in code; delivery of secrets in deployed environments is undefined.
- **Business impact:** Risk of leaking personal data or credentials through logs and the database. Misconfiguration is found late, at the first sync.
- **Technical impact:** Harder operations and incident response.
- **Recommended solution:**
  - `AddOptions<T>().BindConfiguration().ValidateDataAnnotations().ValidateOnStart()` for Unipile, Sync and connection settings.
  - Log the status code plus a truncated, sanitised body. Store a short error code in `LastError`.
  - Split Infrastructure registration so MCP gets no Unipile client (G-17).
  - Use `Read-Host -AsSecureString` and `PGPASSWORD` or a `.pgpass` file in scripts.
  - Decide and document Key Vault access: either `Azure.Extensions.AspNetCore.Configuration.Secrets` with managed identity (package approval needed) or systemd environment files populated by an approved provisioning step.

### G-13: MCP server tools, role limits and question log (P2)
- **Description:** Requirement P2-01 lists 9 tools (employee summary, compare employees, daily trend, customer activity, unanswered, awaiting reply, conversation messages, reply sentiment, sync status). Only `get_employee_summary` exists. P2-02 requires role limits and a log of every question. Read-only is enforced only by the database login.
- **Business impact:** Managers cannot ask most of the example questions in the requirements.
- **Technical impact:** Each tool needs a narrow query service, scoping by the caller's identity and logging. Text-returning tools need privacy approval.
- **Recommended solution:** Implement tools on top of the same Application query services as the dashboard (G-07), so there is no duplicate logic. Inject an identity context (from G-14) into every tool. Write an `McpQueryLog` entry per call, without message text. Default to counts only, and gate text, summary and sentiment tools behind a role and a configuration flag.

### G-14: MCP remote transport and authentication (P2)
- **Description:** The MCP server runs over stdio only. Connecting it to Claude as a custom connector for managers (P2-02) normally requires a remote HTTPS transport with OAuth-based authentication. The exact Claude connector requirements were not verified for this review.
- **Business impact:** Managers cannot use Claude Q&A without running the server locally with database credentials, which is not acceptable.
- **Technical impact:** A new HTTP-hosted MCP endpoint (Streamable HTTP in the C# SDK), Entra ID token validation and per-user scoping.
- **Recommended solution:** Host MCP over HTTP inside a dedicated ASP.NET Core host, or as a route in Web with a separate authorization policy. Authenticate with Entra ID. Map the caller to an employee and role. Keep stdio for developer use. Confirm Claude custom-connector requirements before building.

### G-15: Test coverage and CI database testing (P1)
- **Description:**
  - 7 tests in total.
  - The only integration test returns early and passes when `LINKEDINCHAT_TEST_DB` is unset, which is always the case in CI.
  - No tests for `UnipileClient` mapping, sync pagination and failure paths, `ReportService`, the controller, the worker or the MCP tool.
  - The architecture tests do not cover the hosts.
- **Business impact:** Regressions in metrics or sync reach production unnoticed. The Definition of Done ("tests pass") is not meaningful.
- **Technical impact:** Refactoring the sync (G-04) without a safety net is risky.
- **Recommended solution:**
  - Use Testcontainers for PostgreSQL (package approval needed; GitHub `ubuntu-latest` runners provide Docker), or a `services: postgres` container in CI.
  - Mark database tests with a trait so they fail, not pass, when the database is missing.
  - Add `HttpMessageHandler`-based tests for `UnipileClient` with recorded JSON.
  - Add `WebApplicationFactory` tests per endpoint and role.
  - Add an architecture rule that Infrastructure does not reference the hosts.
  - Publish a coverage summary in CI.

### G-16: Data model incomplete (P1)
- **Description:** No `Customer` entity (the customer is denormalised on `Chat` and not linked across accounts). No `AuditLog`, `SyncRuns`, per-chat sync state, attachments metadata, `Team`, user link, sentiment or summary columns, or retention fields. String columns have no lengths. `app_rw` lacks `DELETE`.
- **Business impact:** No customer-wise reporting across employees, no audit trail, and retention cannot be met.
- **Technical impact:** Each addition is a migration. Designing them together avoids churn.
- **Recommended solution:** Design the Phase 1 schema in one reviewed proposal following [database-design.md](architecture/database-design.md), then deliver it in small, backward-compatible migrations: `Customers`, `Teams`, `AuditLog`, `SyncRuns`, `ChatSyncState`, `Attachments`. Grant `DELETE` to a dedicated retention role rather than to `app_rw`. Record the design in an ADR.

### G-17: Hosts receive more capability than they need (P2)
- **Description:** Every host calls `AddApplication().AddInfrastructure()` and so receives the sync service, the write store and the Unipile client.
- **Business impact:** Larger blast radius if a host is compromised. The MCP read-only promise depends on database configuration alone.
- **Technical impact:** Least-privilege violation. Unnecessary configuration and secrets per host.
- **Recommended solution:** Split registration into `AddPersistenceRead()`, `AddPersistenceWrite()`, `AddUnipile()` and `AddSync()`. MCP uses read-only persistence plus `UseQueryTrackingBehavior(NoTracking)`. Add an architecture test asserting that `LinkedInChat.Mcp` does not resolve `IChatStore` or `IUnipileClient`.

### G-18: Reply and send capability absent (P2, decision needed)
- **Description:** `CLAUDE.md` lists "reply to messages" as current functionality, and the team confirmed the POC can send messages (POC-05 in [poc-baseline.md](poc-baseline.md)). `IUnipileClient` is read-only.
- **Business impact:** If the proof of concept supported replies, users would lose that capability in the platform.
- **Technical impact:** Sending requires write endpoints, per-user authorization (an employee may only send from their own account), audit logging, idempotency keys and storage of the outbound message once Unipile confirms it.
- **Recommended solution:** Confirm whether replying from the platform is in scope; it is not listed in the approved requirements. If it is, add `SendMessageAsync` to the port, a `POST /api/chats/{id}/messages` endpoint restricted to the account owner, and an audit entry. Rely on the webhook or next sync to store the confirmed message.

### G-19: .NET 8 / EF Core 8 out of support (P1)
- **Description:** .NET 8 LTS and EF Core 8 reached end of support on 10 November 2026. No further security patches.
- **Business impact:** Running an unsupported runtime that processes personal data may fail security review and compliance checks.
- **Technical impact:** Vulnerabilities in the runtime or ASP.NET Core will not be fixed. The dependency scan will increasingly flag packages.
- **Recommended solution:** Plan a dedicated, separately approved upgrade to .NET 10 (LTS) with the matching EF Core and Npgsql 10 packages, after the test baseline (G-15) exists. Do it before production go-live. Not changed in this review, as instructed.

### G-20: Dependency hygiene and unverified Release build (P1)
- **Description:** `ModelContextProtocol` uses a floating prerelease range (`0.*-*`), currently resolved to 0.9.0-preview.2. It brings `Microsoft.Extensions.*` 10.0.3 abstractions into a net8.0 host that otherwise uses 8.x. Worker, Mcp and the test projects have never been built locally. A Release build with warnings as errors has not been verified.
- **Business impact:** Builds can break or change behaviour without any code change.
- **Technical impact:** Non-reproducible restores and mixed major versions of the Microsoft.Extensions packages.
- **Recommended solution:** Run `dotnet build -c Release` and `dotnet test` to establish the baseline. Pin `ModelContextProtocol` to an exact, tested version (approval needed). Consider Central Package Management (`Directory.Packages.props`) and a lock file (`RestorePackagesWithLockFile`).

### G-21: Privacy controls (P1, legal dependency)
- **Description:** The draft privacy policy requires logging every view, export and MCP query, role-restricted access to message text, retention (proposed 24 months) and deletion on request. None of this is implemented, and the policy itself is still a draft.
- **Business impact:** Go-live risk under data-protection obligations and internal HR policy. Employee trust.
- **Technical impact:** Needs the `AuditLog` table, an authorization policy for text access, a scheduled retention job and a subject-deletion workflow.
- **Recommended solution:** Implement the audit log together with authentication (G-02), because the same middleware or filter can write both. Add a `CanViewMessageText` policy. Add a retention job in the Worker with a configurable period and dry-run mode. Track the legal sign-off as a release gate.

### G-22: Deployment pipeline incomplete (P2)
- **Description:** The migration step is a stub. MCP is not published. There is no production workflow, no rollback and no smoke test beyond `/health`. The health check assumes port 5000, which is not configured in the repository.
- **Business impact:** Manual, error-prone releases.
- **Technical impact:** Schema and code can be deployed out of step.
- **Recommended solution:** After G-03, apply an idempotent migration script in the deploy job. Publish versioned artifacts. Add a production workflow with environment approval. Keep the previous release folder for rollback. Make the URLs explicit in the systemd units or `appsettings.{Environment}.json`. Extend the smoke test to an authenticated endpoint.

### G-23: Web hardening (P1)
- **Description:** No HTTPS redirection, HSTS, forwarded headers (for Nginx), security headers, rate limiting or antiforgery (needed if cookie authentication and forms are used). `AllowedHosts` is `*`.
- **Business impact:** Weaker posture once the app is internet-facing (port 443 is open in the planned NSG).
- **Technical impact:** Incorrect scheme and IP behind the proxy breaks OIDC redirects and audit IP logging.
- **Recommended solution:** `UseForwardedHeaders` with known proxies, `UseHsts`/`UseHttpsRedirection`, security headers (CSP, X-Content-Type-Options, frame options), the built-in rate limiter on API and webhook routes, antiforgery for cookie-authenticated mutations, and environment-specific `AllowedHosts`.

### G-24: Sync throughput and Unipile call efficiency (P3)
- **Description:** Sequential processing. One attendee call per chat per run even when nothing changed. `SaveChanges` per page.
- **Business impact:** None at 10 accounts. At larger scale, longer sync windows and rate-limit pressure.
- **Technical impact:** Unipile quota consumption.
- **Recommended solution:** Fetch attendees only for new chats or when the name is missing. Batch inserts. Allow bounded per-account parallelism (for example `Parallel.ForEachAsync` with a degree of 2-3 and one scope per account) once G-04 is fixed. Respect Unipile rate-limit guidance.

### G-25: Documentation drift (P3)
- **Description:** The README claims the viewer exists in `wwwroot/`. The edited `CLAUDE.md` claims viewer features. Ports differ between the README and `launchSettings.json`. The runbook references alerts and a health payload that do not exist.
- **Business impact:** Wrong planning assumptions (this review nearly inherited them).
- **Technical impact:** New contributors and AI agents get misleading instructions.
- **Recommended solution:** After G-01 is decided, update the README, `CLAUDE.md` (commit or revert the local edit) and the runbook to describe what actually exists. Mark planned items clearly as planned.
- **Update 2026-12-15:** The README and `CLAUDE.md` now separate the POC from this repository. The runbook and the port mismatch are still open.

### G-26: POC features outside the approved requirements (P1, decision needed)
- **Description:** Two POC features are not in [approved-requirements.md](requirements/approved-requirements.md):
  - **Keyword filter (POC-02):** chats are shown only if a message contains `Procurekey`.
  - **AI summary with Azure OpenAI (POC-07):** P2-03 plans chat summaries through Claude in Phase 2.
- **Business impact:** Users of the POC will expect both. If the platform drops them silently, it looks like a regression. If it keeps them silently, unapproved data processing goes live.
- **Technical impact:** The keyword filter decides what the sync stores and what reports count, so it must be settled before the schema and metrics are final. Sending message text to an external model needs a provider decision, privacy approval (G-21), and keys held in user secrets or Key Vault (G-12).
- **Recommended solution:** Get product decisions on both. For the filter: is it applied at sync time or display time, and is the keyword fixed or configurable? For summaries: Azure OpenAI or Claude? Add whatever is approved to the requirements. Then implement the filter as an Application-level policy with unit tests, and the summary behind an `IChatSummarizer` port, so the provider can be swapped.
