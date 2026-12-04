---
name: generate-tests
description: Generate unit, integration and architecture tests for new or changed code in this solution. Use after implementing a feature or when coverage of metrics, sync or reports is thin.
---
# Generate tests

1. Read the changed code and the acceptance criteria or `docs/requirements/metric-definitions.md`.
2. Choose the lowest level that proves the behaviour:
   - Unit (`tests/LinkedInChat.UnitTests`): Domain rules and Application use cases with fakes for `IUnipileClient` and `IChatStore`.
   - Integration (`tests/LinkedInChat.IntegrationTests`): EF Core and SQL behaviour against PostgreSQL, using `LINKEDINCHAT_TEST_DB`.
   - Architecture (`tests/LinkedInChat.ArchitectureTests`): new layer or dependency rules.
3. Cover: the normal case, each documented edge case, empty input, duplicates, running twice (idempotency), and period boundaries.
4. Name tests `Method_condition_expectedResult`; one reason to fail each; build data in small helpers, no real customer data.
5. Use xUnit (`[Fact]`, `[Theory]`). No mocking library is required; hand-written fakes are preferred.
6. Run `dotnet test`. Report passed, failed and skipped. If a test fails because of a bug, report it; never weaken the assertion.
