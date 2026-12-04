# System architecture

```
LinkedIn -> Unipile -> (REST pull every 30-60 min) -> Worker -> PostgreSQL <- Web API / UI
                                                                    ^
                                                          MCP server (read-only) <- Claude
```

| Component | Responsibility | Runs as |
|---|---|---|
| Unipile | Access to LinkedIn accounts: chats, messages, sending | External service |
| Worker | Scheduled sync (`ISyncService`), records status and errors | systemd service on the VM |
| PostgreSQL | Stores accounts, chats, messages, sync state, audit log | On the VM, localhost only |
| Web | Reports API and UI, login and roles, proof-of-concept chat viewer | Kestrel behind Nginx, HTTPS |
| MCP server | Fixed read-only tools for Claude | stdio process, or HTTPS service later |

## Rules
- Dependency rule `Domain <- Application <- Infrastructure <- hosts`, enforced by architecture tests.
- Secrets from Key Vault through the VM managed identity; none in Git.
- Three database logins: `app_rw` (web, worker), `report_ro` (MCP), `app_migrate` (pipeline migrations only).
- Environments: dev (laptop), staging, production, one VM each (or staging on a second site to save cost).
