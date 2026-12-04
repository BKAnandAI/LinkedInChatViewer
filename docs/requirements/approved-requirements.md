# Approved requirements (summary)

Status: DRAFT until signed by business owner, IT head and information security. Source: requirement document v1.2.

## Why
Employees talk to customers from their own LinkedIn accounts, so managers cannot see customer problems, response speed or cold leads.

## Benefits
- **Employee tracking:** sent, received, response rate and follow-ups per employee.
- **Transparency:** all conversations in one place, role-based access, every view logged.
- **Customer problems visible:** managers read the chat or a short summary of it.
- **Continuity:** history stays with the company when an employee leaves.
- **Instant answers:** ask Claude in plain language instead of exporting Excel files.

## Phase 1: database, sync and reports (about 8 weeks)
| ID | Requirement |
|---|---|
| P1-01 | Connect to Unipile with a server-side API key for every configured LinkedIn account |
| P1-02 | Load chats, customers and messages into PostgreSQL: history first, then new records; unique by Unipile message id |
| P1-03 | Scheduled sync job every 30 minutes (configurable up to 60); record last sync time and error per account |
| P1-04 | Reports: employee summary, customer-wise activity, daily and weekly trend, follow-up list, filters, Excel/CSV export, click-through to the full chat |
| P1-05 | Company sign-in; roles Admin, Manager, Team lead, Employee; audit log of views and exports |

## Phase 2: MCP server and Claude Q&A (about 5 weeks)
| ID | Requirement |
|---|---|
| P2-01 | Read-only MCP server with fixed tools: employee summary, compare employees, daily trend, customer activity, unanswered, awaiting our reply, conversation messages, reply sentiment, sync status |
| P2-02 | Connect the MCP server to Claude as a custom connector; role limits and a log of every question |
| P2-03 | Chat summary: issue, replies given, status, next step |
| P2-04 | Positive / neutral / negative classification of customer replies, stored with the message |

## Example questions
- How many messages did Employee 1 send and receive this month?
- How many positive and negative responses did customers give this month?
- Summarise Employee 2's conversation with [customer].
- Which customers have not replied for 5 days?

## Running cost (estimate, confirm before purchase)
| Item | Per month |
|---|---|
| Unipile (up to 10 accounts) | about $50-55 |
| Azure VM (web API, worker, PostgreSQL), Linux B2as_v2 / Windows | about $36 / $43 (larger B2ms about $65 / $71) |
| Disk and backup | about $10-15 |
| Total | about $95-135 Linux, $105-140 Windows |

Excluded: taxes, development effort, Claude plan for managers.

## Open decisions
Metric definitions, sync interval and account count, running cost and VM type, whether Claude may read message text, HR/legal policy on consent and retention.
