---
name: unipile-integration
description: Add or change how the platform talks to Unipile: new endpoint, new field mapping, webhook handler, pagination or rate-limit handling. Use for any change in Infrastructure/Unipile or SyncService.
---
# Unipile integration change

1. Check the current Unipile API documentation for the endpoint, fields, pagination and limits. Do not rely on memory.
2. Extend the port first: add the method and record to `Application/Abstractions.cs`.
3. Implement it in `Infrastructure/Unipile/UnipileClient.cs`. Parse defensively: fields can be missing, `is_sender` can be `0`/`1` or a boolean, lists are cursor paged and newest first.
4. Never log the API key or message text. Errors include status code and Unipile's error body only.
5. Keep `SyncService` idempotent and incremental: re-running must not create duplicates, and one failing account must not stop others.
6. Test with a fake `IUnipileClient` in `tests/LinkedInChat.UnitTests`. Real API calls are never made from tests.
7. Webhooks: verify the sender before trusting the payload, store the raw event, process it asynchronously, and keep the scheduled sync as the safety net.
8. Update `docs/architecture/sync-architecture.md` and, if failure handling changes, `docs/runbooks/unipile-sync-failures.md`.
