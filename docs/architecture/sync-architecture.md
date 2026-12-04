# Sync architecture

`SyncService` (Application) is called by `SyncWorker` every `Sync:IntervalMinutes` (default 30).

1. List LinkedIn accounts from Unipile.
2. For each account, read chats newest first. Stop when a chat is older than the last successful sync minus a 5 minute overlap.
3. For each chat: read the customer (attendee that is not us), upsert the chat, then read messages newest first and stop at the first page with nothing new.
4. Record `LastSyncAt` (start time of the run) on success, or `LastError` on failure. One failing account does not stop the others.

The first run has no `LastSyncAt`, so it loads the complete history. Re-running is always safe because messages are unique by id.

## Planned
- Webhook endpoint for near real-time messages; the scheduled job stays as the safety net.
- Backoff on Unipile 429 responses (the HTTP client already uses the standard resilience handler).
- `/health` reporting the age of the last successful sync; alert when older than 2 hours.
