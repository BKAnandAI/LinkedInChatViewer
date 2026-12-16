# LinkedInChat – AI Software Factory

## Project Overview
LinkedInChat is an ASP.NET Core application that integrates with Unipile to centralize LinkedIn conversations between employees and customers.

The goal is to provide managers with centralized conversation visibility, reporting, follow-up tracking, and AI-powered insights.

## Existing Application
There are two separate things. Do not confuse them.

**Proof of concept (POC). Not in this repository.**
- A .NET 8 web app that reads live from Unipile and stores no conversation data.
- Features: chat UI at `/`, keyword filter (`Procurekey`), customer profile header, load older messages, send a message, auto-refresh, AI chat summary (Azure OpenAI), and an analytics page at `/report.html`.
- The full list, and how it compares with this repository, is in `docs/poc-baseline.md`. The features were reported by the team and have not been checked against source code.
- Do not assume any POC feature exists in this repository. Check the code first.

**This repository. Scaffold of the target platform.**
- Target framework: net8.0 for all projects. .NET 8 is out of support. Do not upgrade without approval.
- Present: Domain, Application and Infrastructure layers. A Worker that syncs Unipile to PostgreSQL. `GET /api/reports/employee-summary` and `/health` in Web. One MCP tool (`get_employee_summary`). The initial EF Core migration is committed.
- Milestone A (POC parity, ADR 0002): a chat UI in `wwwroot` (`/` and `/report.html`), `IConversationService`, the keyword filter, sending, an Azure OpenAI summary (`IChatSummarizer`) and an activity report. The chat APIs are gated by `ChatUi:Enabled`, which is on in Development only.
- ADR 0003: the UI reads only from PostgreSQL (`IConversationReadStore`). Only sending calls Unipile. Customer profiles are in the `Customers` table, filled by the Worker every 5 minutes within a daily lookup cap.
- Absent: authentication and roles, webhooks, audit log, sync fixes (G-04).
- Current state and gaps: `docs/current-state-analysis.md`, `docs/gap-analysis.md`.

## Target Architecture
- ASP.NET Core Web Application
- Clean Architecture
- PostgreSQL
- Entity Framework Core
- Background Worker for synchronization
- Unipile API and Webhooks
- Authentication and Role-Based Authorization
- Reporting Dashboard
- Read-only MCP Server for Claude integration

## Development Rules
1. Always inspect existing code before making changes.
2. Do not remove or break existing functionality.
3. Follow SOLID principles and Clean Architecture.
4. Use dependency injection.
5. Keep business logic out of controllers.
6. Use asynchronous programming for I/O operations.
7. Follow secure coding practices.
8. Never hardcode API keys, passwords, or connection strings.
9. Write unit tests for new business logic.
10. Add integration tests for API and database functionality.
11. Document significant architectural decisions.

## Unipile Integration
- Follow official Unipile API documentation.
- Handle pagination, rate limits, retries, and errors.
- Ensure message synchronization is idempotent.
- Never assume that a successful API response means all messages have been synchronized.

## Database Rules
- Use PostgreSQL and Entity Framework Core.
- Maintain database migrations.
- Add appropriate indexes and unique constraints.
- Store external message IDs to prevent duplicate records.

## AI Software Factory Rules
For every new feature:
1. Analyze requirements.
2. Identify affected modules.
3. Propose an implementation plan.
4. Wait for approval before major changes.
5. Implement the feature.
6. Generate automated tests.
7. Perform code review and security review.
8. Update documentation.

## Definition of Done
- Code builds successfully.
- Tests pass.
- No existing functionality is broken.
- Security checks are completed.
- Documentation is updated.
- Changes are committed through a reviewed pull request.