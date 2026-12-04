---
name: analyze-requirement
description: Turn a business request or manager question into requirements, acceptance criteria and open questions for the LinkedIn Chat Platform. Use when someone describes a new report, metric, MCP tool or change, before any design or code.
---
# Analyze a requirement

1. Read `docs/requirements/approved-requirements.md` and `docs/requirements/metric-definitions.md`.
2. Write the decision the manager wants to make, in one sentence.
3. List requirements as "The system shall ..." with IDs that continue the numbering in the approved requirements.
4. Write acceptance criteria as Given / When / Then with a small worked example (3 to 5 messages and the expected numbers).
5. Say which metric definition applies. If none fits, propose one and mark it "needs approval".
6. State the privacy impact: counts only, or message text? Who may see it?
7. List open questions for the business owner.
8. Save the result to `docs/requirements/` as a new file or an addition, and stop. Do not design or code.

Output format: short headings, tables for requirements, no more than one page.
