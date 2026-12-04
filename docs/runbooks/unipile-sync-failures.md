# Runbook: Unipile sync failures

## Symptoms
Reports look stale, `/health` shows an old last sync, alert "no successful sync for 2 hours", or an account has `LastError` set.

## Check
1. Worker running: `systemctl status linkedinchat-worker`, then `journalctl -u linkedinchat-worker -n 200`.
2. Which account failed:
   `SELECT "Id","DisplayName","LastSyncAt","LastError" FROM "Accounts" ORDER BY "LastSyncAt";`
3. Unipile dashboard: is the LinkedIn account connected, or does it need re-authentication (credentials, 2FA, checkpoint)?

## Common causes and fixes
| Cause | Fix |
|---|---|
| Account disconnected or checkpoint | Employee reconnects the account in Unipile, next run recovers |
| 401 or 403 from Unipile | API key rotated or wrong: check Key Vault secret `Unipile--ApiKey` and restart the worker |
| 429 too many requests | Increase `Sync:IntervalMinutes`; check for a second process syncing |
| Database connection refused | Check PostgreSQL service, disk space and the `app_rw` password in Key Vault |
| Unipile outage | Wait; the next scheduled run picks up everything missed |

## After the fix
Run the worker once, confirm `LastSyncAt` moves forward and `LastError` is empty, and note the incident and cause in the team log.
