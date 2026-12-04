# ADR 0001: Use PostgreSQL for the reporting database

- Status: Accepted
- Date: 2026-12-04

## Context
We need our own store for Unipile data so reports and the MCP server do not depend on live API calls.

## Decision
PostgreSQL on the application VM, accessed with EF Core and Npgsql.

## Consequences
- No licence cost; works on Linux and Windows VMs.
- We own backups, patching and restore tests.
- If maintenance becomes a burden, move to Azure Database for PostgreSQL Flexible Server without code changes.

Template for new ADRs: Context, Decision, Consequences, Status, Date. Number them in order.
