---
name: code-review
description: Review the current branch (git diff against main) for correctness, architecture, tests, privacy and security before a pull request. Use before every pull request.
---
# Code review

1. Run `git diff main...HEAD --stat` then read the full diff.
2. Check, in this order:
   - Correctness: matches acceptance criteria and metric definitions; null, empty and time-zone cases; `CancellationToken` passed through.
   - Architecture: dependency rule respected (`Domain <- Application <- Infrastructure <- hosts`), no business logic in hosts, no duplicate metric logic.
   - Data: migration reviewed, backward compatible, indexes justified; sync still idempotent.
   - Tests: new behaviour covered, no skipped or weakened tests, `dotnet test` passes.
   - Security and privacy: no secrets, no message text in logs, endpoints authorized, MCP tools read only and size capped. For anything sensitive, invoke the `security-reviewer` agent.
   - Maintainability: small functions, clear names, no dead code, docs updated.
3. Report findings as Must fix / Should fix / Nice to have, each with file and line and a suggested change.
4. End with a verdict: Ready, Ready after fixes, or Not ready.

Do not change code during a review unless asked.
