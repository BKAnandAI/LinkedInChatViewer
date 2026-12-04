# Privacy and data handling (DRAFT: needs HR and legal approval)

## What we store
Business LinkedIn conversations of connected employee accounts: customer name and profile id, message text, timestamps, attachment names.

## Rules
- Employees are told in writing that business conversations of connected accounts are stored and reported.
- Access is role based. Employees see their own data, managers see their teams. Every report view, export and MCP query is logged.
- Message text is personal data. It is not written to application logs.
- Claude tools return counts by default. Message text, chat summaries and sentiment are available only to approved roles, after the security team confirms the Claude plan's data-handling terms.
- Retention: message text kept for [24] months, then deleted. Deletion on request is supported.
- Secrets live in Key Vault. Production data is never copied to developer machines.

## Open items
Retention period, consent wording, role list for message text access, LinkedIn terms-of-use review by legal.
