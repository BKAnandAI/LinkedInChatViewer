# LinkedIn Chat Platform

Stores LinkedIn conversations (through Unipile) in our own PostgreSQL database, reports on employee and customer activity, and lets managers ask Claude questions through an MCP server.

| Phase | Scope |
|---|---|
| Proof of concept | Live viewer of chats (done, kept in `wwwroot/` of the Web project) |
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
