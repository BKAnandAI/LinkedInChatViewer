# ADR 0003: The chat UI reads from the database; customers get their own table

- Status: Accepted
- Date: 2026-12-16
- Supersedes: decisions 1 and 2 of [ADR 0002](0002-live-conversation-viewer.md) (live Unipile reads, cached keyword scan)

## Context
In ADR 0002 the chat UI read live from Unipile. On 2026-12-16 the product owner decided that **all data shown in the app comes from our PostgreSQL database**: the chat list, messages, customer profile, AI summary and reports. The reports already read the database.

Two things were missing from the database:
- the customer's photo, headline, job title and company;
- a sync interval short enough for a chat screen.

## Decision
1. **Read path.** `ConversationService` reads only through a new port, `IConversationReadStore`, implemented in Infrastructure by `ConversationReadStore`. It reads:
   - accounts, with their last sync time and error
   - chats
   - messages
   - the customer profile
   - the summary transcript

   It calls `IUnipileClient` for one thing only: `SendMessageAsync`.
2. **Customers table.** There is one row per LinkedIn member, keyed by Unipile `provider_id`, and `Chats.CustomerProviderId` points to it. A person who talks to several employees is stored and looked up once. There is no foreign key, because a chat is stored before its customer's profile is fetched. Photos are stored as URLs to LinkedIn's copy, never as image bytes.
3. **Profile lookups.**
   - The Worker fills `Customers` in two steps:
     - From chat attendees on every sync, which costs nothing extra: name, picture and headline.
     - Through `GET /users/{id}`: position and company.
   - The `/users` lookups are capped by `Sync:Profiles`:
     - `MaxLookupsPerAccountPerDay` = 80, below Unipile's recommended 100.
     - `MaxLookupsPerRun` = 10.
     - Lookups are repeated after `RefreshAfterDays` = 7, because titles change and LinkedIn photo URLs expire.
   - The daily cap is counted from the database (`ProfileAccountId`, `ProfileSyncedAt`), so it holds across Worker restarts.
   - A failed lookup still records its time, so a broken profile does not burn the quota on every run.
   - Customers from chats synced before this change are picked up gradually, never-fetched first.
4. **Freshness.** The Worker interval is now 5 minutes (`Sync:IntervalMinutes`). Runs are incremental, so they are light. The UI shows "Last synced …" (or the last sync error) for the selected account.
5. **Sending.**
   - The message goes out through Unipile, because only Unipile can deliver to LinkedIn.
   - After that, `ISyncService.SyncChatAsync` fetches that chat's newest messages, so the stored copy keeps Unipile's real message id. The sync never sees two ids for one message.
   - If that follow-up sync fails, the send is still reported as successful, because the message was delivered and an error would invite a duplicate send.
   - Until the stored copy arrives, the UI shows the message as "sent, waiting for sync".
   - Only chats stored for the given account can be written to.
6. **Paging and filters.**
   - Lists use keyset paging on (time, id) with an opaque cursor (`ListCursor`, UTC ticks), so new rows from the sync never shift a page.
   - The keyword filter and the customer-name search are `ILIKE` queries, with `%` and `_` escaped.
7. **Concurrent writers.** The Worker and the Web app (after a send) can store the same message. `ChatStore.AddMessagesAsync` falls back to `INSERT … ON CONFLICT DO NOTHING` when a batch hits a unique violation.

## Consequences
- The chat UI needs the database, the applied `AddCustomers` migration and the Worker running. Without the Worker the UI shows "Not synced yet".
- A new customer message can be up to one sync interval late. Unipile webhooks (roadmap Stage 4) can remove that delay; the read path does not change.
- Opening and refreshing chats no longer calls Unipile, so the in-memory caches and the old scan limits are gone:
  - Removed classes and methods: `KeywordFilter`, `IUnipileClient.GetCustomerAsync`.
  - Removed options: `MaxMessagesToScanPerChat`, `TargetChatsPerPage`, `MaxChatPagesPerRequest`, `ScanConcurrency`.
  - Removed packages: `Microsoft.Extensions.Caching.Abstractions` (Application), `Microsoft.Extensions.Caching.Memory` (unit tests).
  - New options: `Conversations:ChatPageSize` and `Conversations:MessagePageSize`.
- The per-client rate limit now targets sends and summaries rather than chat lists.
- The keyword filter scans `Messages.Text` with `ILIKE`. If that gets slow, add a `pg_trgm` GIN index; on Azure the extension must first be allow-listed.
- Still open from ADR 0002: sign-in, roles, audit log (G-02, G-21) and a send idempotency key. The UI stays localhost-only (`ChatUi:Enabled`).
