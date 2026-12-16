# ADR 0002: Live conversation viewer, keyword filter and AI summary (Milestone A)

- Status: Accepted. Decisions 1 and 2 superseded by [ADR 0003](0003-chat-ui-reads-database.md) on 2026-12-16: the UI now reads from the database.
- Date: 2026-12-15

## Context
The proof of concept (POC) is not in this repository ([poc-baseline.md](../../poc-baseline.md)). The team asked for its features here first ("Milestone A"), before the roadmap's data, identity and webhook stages. Decisions made with the product owner on 2026-12-15:

- Rebuild the UI from the POC feature list, because the POC source is not available.
- Keep Azure OpenAI for chat summaries, as in the POC.
- Apply the `Procurekey` keyword as a display filter that can be configured. All chats are still synced and stored.

## Decision
1. **The viewer reads live from Unipile** through `IConversationService` (Application), not from PostgreSQL. This matches the POC, keeps "load older" and auto-refresh current, and does not depend on the sync defects in gap G-04. The service is the only seam the UI uses, so it can move to database reads later without changing the API.
2. **The keyword filter** is `KeywordFilter`: a case-insensitive substring match on any message text, scanning up to `Conversations:MaxMessagesToScanPerChat` newest messages. Results are cached per chat and last-activity time. A filtered request reads at most `MaxChatPagesPerRequest` Unipile pages, to bound API use.
3. **Sending** uses the documented `multipart/form-data` body with `account_id`, so Unipile refuses a send from the wrong account. **POST is never retried** by the resilience handler, so a customer never receives a message twice.
4. **AI summary** goes through an `IChatSummarizer` port. `AzureOpenAiChatSummarizer` calls the chat completions REST API with `HttpClient`, so no SDK package is needed. The system prompt treats the transcript as data. The newest messages are kept within a character budget.
5. **Message analytics** (`/report.html`, `GET /api/reports/activity`) reads synced messages from PostgreSQL. It buckets them by day, ISO week or month in `Reporting:TimeZone` (default Asia/Kolkata, as in metric-definitions.md) using the pure `MessageActivity` domain logic.
6. **Without sign-in, the viewer is switched off by default.** `ChatUi:Enabled` is true only in `appsettings.Development.json`. When it is false, the conversation endpoints return 404.
7. **Upstream errors are reduced to a status code** (plus Unipile's error type), so response bodies with personal data never reach logs, the database or the browser.

## Consequences
- The viewer needs only Unipile credentials. The report page needs the database, applied migrations and the Worker running.
- The keyword filter costs one or more message-page calls per chat on first view. Caching keeps repeat views cheap, and Unipile documents no limit on the chats and messages routes. Profile lookups (about 100 per account per day, as Unipile recommends) are cached for 24 hours and fall back to attendee data.
- Message text is sent to Azure OpenAI when someone clicks "Summarize". This needs privacy approval before production (G-21).
- **The viewer must not be exposed beyond localhost until sign-in, roles and audit logging exist** (G-02, G-21). Turning on `ChatUi:Enabled` in a shared environment would let anyone read every account's chats and send messages.
- Security review on 2026-12-15. The following were fixed:
  - `AllowedHosts=localhost` in Development.
  - Cross-site `/api` requests are refused (`Sec-Fetch-Site`), which blocks DNS rebinding and CSRF.
  - Rate limits apply to `/api`.
  - The activity report is gated by `ChatUi:Enabled`.
  - Transcript lines are flattened and delimited, against prompt injection.
  - Transport errors are shown with a generic message.
  - Ids are validated.
  - Upstream URLs must use https.
  - The image CSP is limited to `*.licdn.com`.
  - Sends get a 20 s attempt timeout and a clear message on timeout.
- Still open from the review:
  - Audit logging and per-user ownership checks for messages and summaries (G-02, G-21).
  - A server-side idempotency key for sends.
  - `/api/reports/employee-summary` is still unauthenticated (SEC1, which predates this change).
- Later: once sync is reliable (G-04), chat lists and keyword matching can move to SQL over stored messages, and live Unipile is then needed only for sending and freshness.
