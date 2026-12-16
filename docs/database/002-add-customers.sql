START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216102804_AddCustomers') THEN
    DROP INDEX "IX_Chats_AccountId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216102804_AddCustomers') THEN
    CREATE TABLE "Customers" (
        "ProviderId" text NOT NULL,
        "Name" text NOT NULL,
        "PictureUrl" text,
        "Headline" text,
        "Position" text,
        "Company" text,
        "ProfileSyncedAt" timestamp with time zone,
        "ProfileAccountId" text,
        CONSTRAINT "PK_Customers" PRIMARY KEY ("ProviderId")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216102804_AddCustomers') THEN
    CREATE INDEX "IX_Chats_AccountId_LastMessageAt" ON "Chats" ("AccountId", "LastMessageAt" DESC);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216102804_AddCustomers') THEN
    CREATE INDEX "IX_Chats_CustomerProviderId" ON "Chats" ("CustomerProviderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216102804_AddCustomers') THEN
    CREATE INDEX "IX_Customers_ProfileAccountId_ProfileSyncedAt" ON "Customers" ("ProfileAccountId", "ProfileSyncedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216102804_AddCustomers') THEN
    CREATE INDEX "IX_Customers_ProfileSyncedAt" ON "Customers" ("ProfileSyncedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216102804_AddCustomers') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261216102804_AddCustomers', '8.0.11');
    END IF;
END $EF$;
COMMIT;

