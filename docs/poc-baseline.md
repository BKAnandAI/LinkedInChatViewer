# Proof-of-concept baseline (outside this repository)

- Date: 2026-12-15
- Source: feature list supplied by the team on 2026-12-14
- Status: **The proof-of-concept (POC) source code is not in this repository.** This document records what the POC does so the platform can reach feature parity. It is not evidence that the code exists here. See [current-state-analysis.md](current-state-analysis.md) and gap [G-01](gap-analysis.md#g-01-proof-of-concept-conversation-viewer-not-in-repository-p0-decision-needed).
- Verification: the features below were reported by the team. They have **not** been checked against POC source code.

## Update 2026-12-15: rebuilt in this repository (Milestone A)

POC-01 to POC-09 have been rebuilt in this repository from this list. See [ADR 0002](decisions/ADR/0002-live-conversation-viewer.md) and the README section "Running the chat UI locally". Decisions taken: rebuild from scratch, Azure OpenAI for summaries, and the keyword as a display filter that can be configured. POC-10 is deliberately not reproduced: credentials come from user-secrets or Key Vault, never `appsettings.json`. The comparison table below describes the repository **before** Milestone A.

## What the POC is

A .NET 8 web app that runs LinkedIn chat operations through the Unipile API. REST-style controllers (`/api/...`) call a Unipile client service. It reads live from Unipile on every request and stores no conversation data.

## Features

| # | Feature | Details |
|---|---|---|
| POC-01 | Single-page chat UI at `/` | Browse accounts, customers and conversations. Loads the LinkedIn accounts, then the chats for the selected account. |
| POC-02 | Keyword-based chat filtering | A chat is shown only if at least one of its messages contains the keyword (currently `Procurekey`). A matching chat is shown with all of its messages. |
| POC-03 | Customer profile in the chat header | Name, profile image, designation or title, company. |
| POC-04 | Message history paging | "Load older" fetches earlier messages. |
| POC-05 | Send a message | Sends a message to the selected chat. |
| POC-06 | Auto-refresh | Messages refresh periodically while the page is active. |
| POC-07 | AI chat summary | A button summarises the selected chat with Azure OpenAI. The summary appears below the messages. |
| POC-08 | Message analytics page at `/report.html` | Day-wise, week-wise, month-wise or custom date range. Sent and received counts, a total summary and a table breakdown. |
| POC-09 | In-memory caching | Speeds up attendee (customer) lookups. |
| POC-10 | Configuration | Azure OpenAI and Unipile credentials are configured through `appsettings.json`. |

## Comparison with this repository and the requirements

| POC feature | In this repository | In the approved requirements | Related gap |
|---|---|---|---|
| POC-01 Chat UI | No | Implied ("managers read the chat", click-through to the full chat in P1-04) | G-01, G-07 |
| POC-02 Keyword filter | No | **No.** Not mentioned. | G-26 |
| POC-03 Profile header | Partly. Sync stores the customer's name and provider id on `Chat`, but not the image, title or company. | No | G-16 |
| POC-04 Load older | Sync pages through history. There is no read API. | Implied | G-07 |
| POC-05 Send message | No. `IUnipileClient` is read-only. | **No** | G-18 |
| POC-06 Auto-refresh | No | No. Needs fresh data (webhooks). | G-06 |
| POC-07 AI summary | No. The Web `appsettings.json` has an `AzureOpenAI` section, but no code reads it. | P2-03 asks for a chat summary in Phase 2 through Claude. The POC uses Azure OpenAI. | G-26 |
| POC-08 Analytics page | Partly. `GET /api/reports/employee-summary` gives sent and received counts per account for a date range, in UTC. There is no UI and no day, week or month breakdown. | P1-04: daily and weekly trend, filters | G-07, G-08 |
| POC-09 In-memory cache | No | No | G-24 |
| POC-10 Credentials in `appsettings.json` | Committed files hold empty values. Local copies must not hold real values. | Rule: no secrets in Git | G-12 |

## Decisions the team needs to make

1. **Bring the POC source in?** Committing it (G-01) is the only way to apply the rule "do not break existing functionality" to it.
2. **Keyword filter.** Should the platform keep it? If so, should it filter what is synced and stored, or only what is shown? Is the keyword fixed or configurable per team? Filtering at sync time also limits how much personal data is stored.
3. **AI summary provider.** Should the platform keep Azure OpenAI for summaries, or move to Claude as P2-03 and the MCP design assume? Either way, sending message text to a model needs privacy approval (G-21), and the provider's keys belong in user secrets or Key Vault.
4. **Send from the platform.** Is replying in scope (G-18)? If yes, it needs per-account authorization and audit logging.
5. **Report periods.** The POC offers day, week, month and custom ranges. Confirm these as P1-04 requirements, and confirm which time zone defines the periods (G-08).
