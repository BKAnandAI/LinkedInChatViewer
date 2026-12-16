# LinkedIn Chat Platform

Stores LinkedIn conversations (through Unipile) in our own PostgreSQL database, reports on employee and customer activity, and lets managers ask Claude questions through an MCP server.

| Phase | Scope |
|---|---|
| Proof of concept | Live chat viewer, AI summary and analytics page. Done, but **not in this repository**. See [docs/poc-baseline.md](docs/poc-baseline.md). |
| Phase 1 | Unipile connection, PostgreSQL storage, scheduled sync every 30-60 minutes, reports module, login and roles |
| Phase 2 | Read-only MCP server, Claude Q&A, chat summaries, positive/negative response counts |

## Layout
| Path | Purpose |
|---|---|
| `src/LinkedInChat.Domain` | Entities and metric rules. No dependencies |
| `src/LinkedInChat.Application` | Use cases and ports (`IUnipileClient`, `IChatStore`, `ISyncService`) |
| `src/LinkedInChat.Infrastructure` | Unipile HTTP client, EF Core and PostgreSQL |
| `src/LinkedInChat.Web` | Web API, reports, UI |
| `src/LinkedInChat.Worker` | Scheduled sync job |
| `src/LinkedInChat.Mcp` | Read-only MCP server for Claude (stdio) |
| `tests/` | Unit, integration and architecture tests |
| `docs/` | Requirements, architecture, ADRs, privacy, runbooks |
| `.claude/` | Claude Code agents, skills, hooks and permissions |
| `.github/` | CI, security scan, Claude workflow, staging deploy |
| `infra/azure/` | Azure setup notes and commands |

Dependency rule: `Domain <- Application <- Infrastructure <- Web / Worker / Mcp`. Enforced by `tests/LinkedInChat.ArchitectureTests`.

## Quick start
Needs .NET SDK 8, PostgreSQL 15 or newer, PowerShell 7.

```powershell
pwsh scripts/setup-dev.ps1        # SDK check, restore, local secrets (user-secrets)
pwsh scripts/setup-database.ps1 -AppPassword '...' -ReportPassword '...' -MigratePassword '...'
dotnet run --project src/LinkedInChat.Web
dotnet run --project src/LinkedInChat.Worker      # sync job, in another terminal
pwsh scripts/run-tests.ps1
```

Open `http://localhost:5000/health`, then `/api/reports/employee-summary`.

## Running the chat UI locally (Milestone A)
The conversation viewer and the analytics page live in `src/LinkedInChat.Web/wwwroot`. **Every page reads from the PostgreSQL database**, which the Worker fills from Unipile. Only sending a message calls Unipile directly. See [ADR 0002](docs/decisions/ADR/0002-live-conversation-viewer.md) and [ADR 0003](docs/decisions/ADR/0003-chat-ui-reads-database.md).

1. Store secrets with user-secrets. Web and Worker share one store. Never put secrets in `appsettings.json`.
   ```powershell
   $p = 'src/LinkedInChat.Web'
   dotnet user-secrets set 'Unipile:BaseUrl' 'https://<dsn>/api/v1' --project $p
   dotnet user-secrets set 'Unipile:ApiKey' '<key>' --project $p
   # PostgreSQL (Npgsql) connection string. Azure Database for PostgreSQL requires SSL.
   dotnet user-secrets set 'ConnectionStrings:Default' 'Host=<server>.postgres.database.azure.com;Port=5432;Database=<db>;Username=<user>;Password=<password>;SSL Mode=Require' --project $p
   dotnet user-secrets set 'AzureOpenAI:Endpoint' 'https://<resource>.openai.azure.com/' --project $p   # optional, for AI summary
   dotnet user-secrets set 'AzureOpenAI:ApiKey' '<key>' --project $p
   dotnet user-secrets set 'AzureOpenAI:Deployment' 'gpt-4o' --project $p
   ```
   The connection string key is `ConnectionStrings:Default`, not `DefaultConnection`.
2. Create or update the tables in **PostgreSQL**. The database is PostgreSQL only: the project uses the Npgsql EF Core provider, and SQL Server is not supported. Use either option:
   - **Option A, EF Core tools.** `dotnet ef` runs through the Npgsql provider, so it creates PostgreSQL tables. It uses the connection string from step 1.
     ```powershell
     dotnet tool restore
     dotnet ef database update --project src/LinkedInChat.Infrastructure --startup-project src/LinkedInChat.Web
     ```
     If `dotnet tool restore` says `.config/dotnet-tools.json` "came from another computer", run `Unblock-File .config/dotnet-tools.json` once.
   - **Option B, plain SQL with `psql` or pgAdmin.** Run the reviewed scripts in order. Both are idempotent, so running them twice is safe.
     1. [docs/database/initial-migration.sql](docs/database/initial-migration.sql): Employees, Accounts, Chats, Messages.
     2. [docs/database/002-add-customers.sql](docs/database/002-add-customers.sql): the Customers table (photo, headline, title, company) and the chat-list index.
     ```powershell
     psql "host=<server>.postgres.database.azure.com port=5432 dbname=<db> user=<user> sslmode=require" -f docs/database/initial-migration.sql
     psql "host=<server>.postgres.database.azure.com port=5432 dbname=<db> user=<user> sslmode=require" -f docs/database/002-add-customers.sql
     ```
3. Start the sync job, which fills the database. Keep it running.
   ```powershell
   dotnet run --project src/LinkedInChat.Worker
   ```
   - It syncs immediately, then every `Sync:IntervalMinutes` (default 5). A new customer message reaches the UI within one interval.
   - Customer profiles (photo, title, company) are filled in gradually. The cap is `Sync:Profiles:MaxLookupsPerAccountPerDay`, default 80, because Unipile recommends about 100 per account per day. Run only one Worker at a time.
4. In another terminal run `dotnet run --project src/LinkedInChat.Web`, then open `https://localhost:53852/`. The header shows when the selected account was last synced.

| Page | What it does |
|---|---|
| `/` | Accounts, chats (keyword filter `Conversations:Keyword`, default `Procurekey`, and customer-name search), customer profile header, load older, send, auto-refresh, AI summary. All from the database; sending goes through Unipile and then syncs that chat. |
| `/report.html` | Day-wise, week-wise, month-wise or custom range: sent and received counts, totals and a table |

The chat APIs are on only when `ChatUi:Enabled` is true, which is the case in Development only. There is no sign-in yet, so do not expose the app beyond localhost.

## Working with Claude Code
Start `claude` in the repository root. `CLAUDE.md` loads automatically. Typical flow:

1. `/analyze-requirement` turns a request into acceptance criteria.
2. `/create-feature` builds it layer by layer with tests.
3. `/code-review` and `/release-readiness` before the pull request.

Specialist agents (`.claude/agents`) are used automatically or by name, for example "use the database-engineer agent to design the index".

## Rules that never change
- No secrets in Git. Use user-secrets locally and Key Vault in Azure.
- Nothing merges to `main` without a reviewed pull request and passing CI.
- The MCP server only reads, with the `report_ro` database login.
