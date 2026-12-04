# Current architecture (as built)

- Date: 2026-12-04
- Describes what the code does today, not the target. For the target see [architecture/system-architecture.md](architecture/system-architecture.md); for the differences see [gap-analysis.md](gap-analysis.md).
- Diagrams use Mermaid, which renders on GitHub and in most Markdown viewers.

## 1. Context

```mermaid
flowchart LR
    LI[LinkedIn] --> UP[Unipile API]
    UP -- "REST pull, X-API-KEY<br/>every 30 min" --> WK[LinkedInChat.Worker<br/>SyncWorker + SyncService]
    WK -- "EF Core, app_rw" --> DB[(PostgreSQL)]
    WEB[LinkedInChat.Web<br/>ReportsController, /health] -- "EF Core, app_rw" --> DB
    MCP[LinkedInChat.Mcp<br/>stdio] -- "EF Core, report_ro" --> DB
    CALLER[Any HTTP caller<br/>no authentication] --> WEB
    CL[Claude Desktop / Claude Code<br/>local stdio] --> MCP
```

Not present: webhook ingress, UI, identity provider, outbound messages to Unipile.

## 2. Layers and dependencies

```mermaid
flowchart TB
    subgraph Hosts
        WEB[Web]
        WKR[Worker]
        MCP[Mcp]
    end
    INF[Infrastructure<br/>UnipileClient, AppDbContext,<br/>ChatStore, ReportService]
    APP[Application<br/>ports + SyncService]
    DOM[Domain<br/>entities + ChatMetrics]
    WEB --> APP & INF
    WKR --> APP & INF
    MCP --> APP & INF
    INF --> APP & DOM
    APP --> DOM
```

| Layer | Contents | External packages |
|---|---|---|
| Domain | `Employee`, `LinkedInAccount`, `Chat`, `Message`, `ChatMetrics`, `EmployeeSummary` | none |
| Application | `IUnipileClient`, `IChatStore`, `IReportService`, `ISyncService`, Unipile DTOs, `SyncService`, `AddApplication()` | DI and Logging abstractions 8.0.2 |
| Infrastructure | `UnipileClient` + `UnipileOptions`, `AppDbContext`, `ChatStore`, `ReportService`, `AddInfrastructure()` | EF Core 8.0.11, Npgsql EF 8.0.10, Http.Resilience 8.10.0 |
| Web | `Program`, `ReportsController` | EF Core Design (build-time only) |
| Worker | `Program`, `SyncWorker`, `SyncOptions` | Hosting 8.0.1 |
| Mcp | `Program`, `ReportTools` | Hosting 8.0.1, ModelContextProtocol `0.*-*` (0.9.0-preview.2) |

Rules enforced by [ArchitectureTests](../tests/LinkedInChat.ArchitectureTests/LayerRulesTests.cs): Domain references nothing in the solution and no EF Core; Application references neither Infrastructure, the hosts nor EF Core.

### Service registrations

| Registration | Lifetime | Registered by | Used by |
|---|---|---|---|
| `ISyncService -> SyncService` | Scoped | `AddApplication` | Worker. Also registered, unused, in Web and Mcp. |
| `AppDbContext` (Npgsql, `ConnectionStrings:Default`) | Scoped | `AddInfrastructure` | all hosts |
| `IChatStore -> ChatStore` | Scoped | `AddInfrastructure` | Worker. Also registered, unused, in Web and Mcp. |
| `IReportService -> ReportService` | Scoped | `AddInfrastructure` | Web, Mcp |
| `IUnipileClient -> UnipileClient` (typed `HttpClient` + standard resilience) | Transient | `AddInfrastructure` | Worker. Also registered, unused, in Web and Mcp. |
| `UnipileOptions` (section `Unipile`) | Options | `AddInfrastructure` | `UnipileClient` |
| `SyncOptions` (section `Sync`) | Options | Worker `Program` | `SyncWorker` |

All three hosts call the same `AddApplication().AddInfrastructure(config)`, so each host is given more capability than it needs.

## 3. Runtime flows

### 3.1 Scheduled sync (Worker)

```mermaid
sequenceDiagram
    participant T as PeriodicTimer
    participant W as SyncWorker
    participant S as SyncService
    participant U as UnipileClient
    participant C as ChatStore (one DbContext per run)
    T->>W: tick (immediately, then every IntervalMinutes)
    W->>S: RunAsync (new DI scope)
    S->>U: GET accounts?limit=100
    loop each LinkedIn account (sequential)
        S->>C: UpsertAccount, GetLastSync
        loop chat pages (limit 20, newest first)
            S->>U: GET chats?account_id&cursor
            alt chat.timestamp < LastSyncAt - 5 min
                S-->>S: stop paging chats
            else
                S->>U: GET chats/{id}/attendees
                S->>C: UpsertChat (SaveChanges)
                loop message pages (limit 50, newest first)
                    S->>U: GET chats/{id}/messages?cursor
                    S->>C: AddMessages: insert unknown ids (SaveChanges)
                    alt nothing new on this page
                        S-->>S: stop paging messages
                    end
                end
            end
        end
        S->>C: MarkSynced(startedAt) or MarkSynced(error)
    end
    S-->>W: SyncResult(accounts, newMessages, failed)
```

Known defects in this flow (details in [current-state-analysis.md section 5](current-state-analysis.md#5-how-accounts-customers-conversations-and-messages-are-retrieved)):
- S1: a partially synced chat never backfills.
- S2: one failed `SaveChanges` poisons the shared context for the rest of the run.
- S3: check-then-insert is not concurrency safe.

### 3.2 Report request (Web)

`GET /api/reports/employee-summary?from&to` goes to `ReportsController`. The default range is the current UTC month. The controller calls `ReportService`, which runs one query joining Messages, Chats and Accounts filtered by `SentAt`, loads full `Message` entities into memory, groups by account and applies `ChatMetrics.Summarize` per group. The response is `{ from, to, items: [{ employee, summary }] }`. There is no authentication, no authorization and no paging.

### 3.3 MCP tool (Claude)

Claude starts the `LinkedInChat.Mcp` process over stdio and calls `get_employee_summary(from, to, employee?)`. Dates are `yyyy-MM-dd` interpreted as UTC, and `to` is inclusive. The tool calls `ReportService`, applies an optional case-insensitive substring filter on the account display name, and returns a JSON string. Read-only access depends on the database login `report_ro`; the code itself registers write-capable services.

## 4. Data model

```mermaid
erDiagram
    Employees ||--o{ Accounts : "EmployeeId (optional, never set)"
    Accounts ||--o{ Chats : AccountId
    Chats ||--o{ Messages : ChatId
    Employees {
        int Id PK
        text Name
        text Email
        text Team
    }
    Accounts {
        text Id PK "Unipile account id"
        text DisplayName
        int EmployeeId FK
        timestamptz LastSyncAt
        text LastError
    }
    Chats {
        text Id PK "Unipile chat id"
        text AccountId FK
        text CustomerProviderId
        text CustomerName
        timestamptz LastMessageAt
    }
    Messages {
        text Id PK "Unipile message id"
        text ChatId FK
        bool IsSender
        text Text
        timestamptz SentAt
    }
```

Indexes: `Chats(AccountId)`, `Messages(ChatId, SentAt)`, `Messages(IsSender, SentAt)`.

The schema is defined only by the EF model. **No migrations are committed.** The table and column names above follow EF Core defaults and are not verified against a generated migration.

Database roles (scripted in [setup-database.ps1](../scripts/setup-database.ps1), not in code):

| Role | Privileges | Used by |
|---|---|---|
| `app_migrate` | Owner of the database | migrations (pipeline step not yet enabled) |
| `app_rw` | SELECT, INSERT, UPDATE (no DELETE) | Web, Worker |
| `report_ro` | SELECT | Mcp |

## 5. Configuration

| Key | Web | Worker | Mcp | Committed value |
|---|---|---|---|---|
| `ConnectionStrings:Default` | yes (`app_rw`) | yes (`app_rw`) | yes (`report_ro`) | localhost, password empty |
| `Unipile:BaseUrl` | yes (unused) | yes | yes (unused) | Unipile host placeholder |
| `Unipile:ApiKey` | yes (unused) | yes | yes (unused) | empty |
| `Sync:IntervalMinutes` | | yes | | 30 |
| `AllowedHosts` | `*` | | | |

Intended secret sources: `dotnet user-secrets` locally ([setup-dev.ps1](../scripts/setup-dev.ps1)) and Azure Key Vault in deployed environments ([infra/azure/README.md](../infra/azure/README.md)). No Key Vault configuration provider is referenced in code. How Key Vault values reach the processes is not defined in the repository. No options are validated at startup.

## 6. Cross-cutting concerns

| Concern | Current implementation |
|---|---|
| Authentication / authorization | None |
| Logging | Default console logger. MCP logs to stderr. No sink, no correlation ids. |
| Health | `/health` returns a static `ok`. No database or sync-age check. |
| Metrics / tracing | None |
| Resilience | Standard HTTP resilience handler on the Unipile client (retry, circuit breaker, timeouts) |
| Error handling | Per-account try/catch in sync, per-run try/catch in the worker. Nothing global in Web or Mcp. |
| Validation | None |
| Caching | None |
| Time zones | UTC everywhere (the specification requires a configured zone, default Asia/Kolkata) |

## 7. Build, CI and deployment

| Item | State |
|---|---|
| Build settings | [Directory.Build.props](../Directory.Build.props): net8.0, nullable, `latest-recommended` analyzers, `TreatWarningsAsErrors` in Release |
| CI ([dotnet-ci.yml](../.github/workflows/dotnet-ci.yml)) | restore, Release build, test with coverage, fail on vulnerable packages. No PostgreSQL service, so the integration test no-ops. |
| Security ([security.yml](../.github/workflows/security.yml)) | CodeQL (C#, no build), dependency review on PRs, weekly schedule. Dependabot for NuGet and Actions. |
| Deploy ([deploy-staging.yml](../.github/workflows/deploy-staging.yml)) | On push to `main`: test, publish Web and Worker (not Mcp), self-hosted runner on the staging VM, rsync, restart systemd units, curl `localhost:5000/health`. **The migration step is a placeholder.** No production workflow and no rollback. |
| Claude automation | [claude.yml](../.github/workflows/claude.yml) (`@claude` in issues and PRs). Project agents, skills and hooks in `.claude/`. |
| Target hosting (documented, not verified) | One Linux VM per environment running Web (Kestrel behind Nginx), Worker and PostgreSQL. Key Vault with managed identity. |
