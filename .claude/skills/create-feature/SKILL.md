---
name: create-feature
description: Build a new feature end to end across the layers (Domain, Application, Infrastructure, host) with tests, following the architecture rules. Use after requirements are clear, for example a new report, endpoint or MCP tool.
---
# Create a feature

1. Confirm the acceptance criteria exist (run `analyze-requirement` if not).
2. Create a branch: `git checkout -b feature/<short-name>`.
3. Plan the change in a few lines: which projects, which interfaces. If it spans more than two projects or needs a schema change, use the `solution-architect` agent first.
4. Implement from the inside out:
   - Domain: entities and rules (metrics only in `ChatMetrics.cs`).
   - Application: interface and use case; no EF Core or HTTP types.
   - Infrastructure: implementation; schema changes through the `database-migration` skill.
   - Web, Worker or Mcp: thin wiring only. New MCP tools are read only, typed, and capped in size.
5. Add tests with the `generate-tests` skill, test first where practical.
6. Run `dotnet build` and `dotnet test`; fix everything, do not skip tests.
7. Update docs: metric definitions, architecture notes, runbook if operations change.
8. Run `code-review`, then commit with a clear message. Do not push; a human opens the pull request.

Stop and ask if the work needs a new package, a new secret, or changes outside the agreed scope.
