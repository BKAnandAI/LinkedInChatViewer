# Database design (PostgreSQL)

| Table | Key | Notes |
|---|---|---|
| Employees | Id | Name, email, team |
| Accounts | Id (Unipile account id) | DisplayName, EmployeeId, LastSyncAt, LastError |
| Chats | Id (Unipile chat id) | AccountId, CustomerProviderId, CustomerName, LastMessageAt |
| Messages | Id (Unipile message id) | ChatId, IsSender, Text, SentAt |

Planned for Phase 1/2: Attachments (metadata), AuditLog, ChatSummaries (Phase 2), Sentiment column on Messages (Phase 2), DailyEmployeeStats (only if reports become slow).

## Indexes
- `Messages (ChatId, SentAt)` for chat view and first-response logic.
- `Messages (IsSender, SentAt)` for sent/received counts per period.
- `Chats (AccountId)`.

## Rules
- Unipile ids are primary keys, so re-running a sync cannot create duplicates.
- Times are stored as UTC (`timestamptz`).
- Schema changes only through EF Core migrations, applied by the pipeline as `app_migrate`.
- Migrations must be backward compatible with the previous release so rollback works.
- The MCP login (`report_ro`) can only SELECT; plan reporting views for it.
- Backups: nightly `pg_dump`, 30 days, restore tested quarterly.
