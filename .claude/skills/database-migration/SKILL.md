---
name: database-migration
description: Change the PostgreSQL schema safely with an EF Core migration. Use when adding or changing tables, columns, indexes or reporting views.
---
# Database migration

1. Change the entity in `Domain` and the mapping in `Infrastructure/Persistence/AppDbContext.cs`.
2. Create the migration:
   `dotnet ef migrations add <PascalCaseName> --project src/LinkedInChat.Infrastructure --startup-project src/LinkedInChat.Web --output-dir Persistence/Migrations`
3. Read the generated `Up` and `Down`. Check:
   - Backward compatible: add before remove; new columns nullable or with a default, so the previous release still works for a rollback.
   - Index justified by a real query; times are `timestamptz` (UTC).
   - No data loss, no long table locks on large tables (`Messages` will be large).
4. Never edit a migration that has been applied to any shared database; add a new one.
5. Update `docs/architecture/database-design.md`.
6. Add or update an integration test in `tests/LinkedInChat.IntegrationTests` (set `LINKEDINCHAT_TEST_DB`).
7. Do not run `dotnet ef database update` against staging or production. The pipeline applies migrations as the `app_migrate` role; locally you may run it on your own database after approval.
