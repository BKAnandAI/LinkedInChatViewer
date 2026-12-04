# Metric definitions

Single source of truth. Implemented only in `src/LinkedInChat.Domain/ChatMetrics.cs`; unit tests live in `ChatMetricsTests`.
Period boundaries use the configured time zone (default Asia/Kolkata). A message belongs to the period of its `SentAt`.

| Metric | Definition |
|---|---|
| Messages sent | Messages in the period where the employee's account is the sender (`IsSender = true`) |
| Messages received | Messages in the period sent by the customer |
| Contacted customers | Chats in the period where the employee sent at least one message |
| Responded customers | Contacted customers who sent a message after the employee's first message in the period |
| Response rate | Responded customers / contacted customers (0 when none contacted) |
| First-response time | Time from the employee's first message to the customer's first later message (median and average) |
| Unanswered | Employee's message is the latest in the chat and the customer has not replied for N days (default 3) |
| Awaiting our reply | Customer's message is the latest in the chat and the employee has not replied |
| Positive / neutral / negative response | Sentiment of a customer reply, classified by Claude and stored with the message (Phase 2, indicative) |

## Edge cases
- A customer message before our first message is not a response.
- A chat where we never wrote is not counted as contacted.
- Messages are never counted twice: the Unipile message id is unique.

Changing a definition needs approval from the business owner and an ADR.
