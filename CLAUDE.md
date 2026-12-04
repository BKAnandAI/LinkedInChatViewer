# LinkedInChat – AI Software Factory

## Project Overview
LinkedInChat is an ASP.NET Core application that integrates with Unipile to centralize LinkedIn conversations between employees and customers.

The goal is to provide managers with centralized conversation visibility, reporting, follow-up tracking, and AI-powered insights.

## Existing Application
- Framework: ASP.NET Core 8 (verify actual target framework before changing).
- Integration: Unipile API.
- Current functionality:
  - Display customer conversations.
  - View sent and received messages.
  - Search conversations.
  - Load older messages.
  - Reply to messages.
  - Auto-refresh conversations.
- Current application does not persist conversation data.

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