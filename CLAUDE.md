# LinkedIn Chat Platform: project memory for Claude Code

## Purpose
Copy LinkedIn conversations from Unipile into PostgreSQL, report per employee and customer, and let managers ask Claude questions through an MCP server. Managers use it to track employee outreach and to understand customer problems from the chat or its summary.

## Architecture (Clean Architecture, .NET 8)
`Domain <- Application <- Infrastructure <- Web / Worker / Mcp`
- Domain: entities and metric rules, no packages.
- Application: interfaces and use cases. Never reference EF Core, HttpClient details or Infrastructure.
- Infrastructure: `UnipileClient`, EF Core `AppDbContext`, stores. Implements Application interfaces.
- Web, Worker, Mcp: thin hosts. No business logic.
Architecture tests fail the build if the rule is broken. Do not weaken them.

## Commands
- Build: `dotnet build`
- Test all: `dotnet test` (or `pwsh scripts/run-tests.ps1`)
- Format: `dotnet format`
- Migration: `dotnet ef migrations add <Name> --project src/LinkedInChat.Infrastructure --startup-project src/LinkedInChat.Web --output-dir Persistence/Migrations`
- Run web: `dotnet run --project src/LinkedInChat.Web`; sync job: `dotnet run --project src/LinkedInChat.Worker`

## Conventions
- C# 12, nullable enabled, file-scoped namespaces, async all the way with `CancellationToken`.
- Metrics are defined only in `docs/requirements/metric-definitions.md` and implemented only in `Domain/ChatMetrics.cs`. Do not duplicate the logic in SQL, controllers or MCP tools.
- Unipile message id is the primary key of `Messages`. Sync must stay idempotent.
- Every new behaviour needs a unit test. Database behaviour needs an integration test.
- Small pull requests, one concern each, linked to an issue.

## Security and privacy (must follow)
- Never read, print or commit secrets, `.env`, `appsettings.Production.json` or `secrets/`.
- Never put API keys or passwords in code, tests, docs or logs. Use configuration.
- The MCP server is read-only. No write tools, no free-form SQL. Add one narrow tool per question.
- Message text is personal data. Do not log it. Default MCP tools return counts only; text tools need explicit approval in `docs/security/privacy-policy.md`.
- Do not push, force-push or change branch protection. A human opens and merges pull requests.

## Workflow
1. Read `docs/requirements/approved-requirements.md` and the relevant architecture doc first.
2. Use skills: `analyze-requirement`, `create-feature`, `unipile-integration`, `database-migration`, `generate-tests`, `code-review`, `release-readiness`.
3. Use agents for specialist work: requirement-analyst, solution-architect, dotnet-developer, unipile-integration, database-engineer, qa-engineer, security-reviewer, devops-engineer.
4. Record significant decisions as an ADR in `docs/decisions/ADR/`.

## Definition of done
Builds without warnings in Release, tests pass, architecture tests pass, docs and ADR updated, no secrets, migration reviewed, reviewer approved.
