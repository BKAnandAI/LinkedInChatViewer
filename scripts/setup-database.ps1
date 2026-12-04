<#
 Creates the local PostgreSQL database and the three roles, then applies EF Core migrations.
 Requires psql on PATH and a PostgreSQL admin login.
   pwsh scripts/setup-database.ps1 -AdminUser postgres -AppPassword '...' -ReportPassword '...' -MigratePassword '...'
#>
param(
    [string]$HostName = 'localhost',
    [int]$Port = 5432,
    [string]$AdminUser = 'postgres',
    [string]$Database = 'linkedinchat',
    [Parameter(Mandatory)] [string]$AppPassword,       # app_rw      : web app and sync worker
    [Parameter(Mandatory)] [string]$ReportPassword,    # report_ro   : MCP server, read only
    [Parameter(Mandatory)] [string]$MigratePassword    # app_migrate : schema changes, used by pipeline only
)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

function Run-Sql([string]$db, [string]$sql) {
    $sql | psql -h $HostName -p $Port -U $AdminUser -d $db -v ON_ERROR_STOP=1 -q
    if ($LASTEXITCODE -ne 0) { throw "psql failed" }
}

Write-Host 'Creating database and roles' -ForegroundColor Cyan
Run-Sql 'postgres' @"
DO `$`$ BEGIN
  IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'app_migrate') THEN CREATE ROLE app_migrate LOGIN PASSWORD '$MigratePassword'; END IF;
  IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'app_rw')      THEN CREATE ROLE app_rw      LOGIN PASSWORD '$AppPassword'; END IF;
  IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'report_ro')   THEN CREATE ROLE report_ro   LOGIN PASSWORD '$ReportPassword'; END IF;
END `$`$;
"@
$exists = (psql -h $HostName -p $Port -U $AdminUser -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname='$Database'")
if (-not $exists) { Run-Sql 'postgres' "CREATE DATABASE $Database OWNER app_migrate;" }

Write-Host 'Applying migrations as app_migrate' -ForegroundColor Cyan
$migrateConn = "Host=$HostName;Port=$Port;Database=$Database;Username=app_migrate;Password=$MigratePassword"
if (-not (Test-Path 'src/LinkedInChat.Infrastructure/Persistence/Migrations')) {
    dotnet ef migrations add Initial --project src/LinkedInChat.Infrastructure --startup-project src/LinkedInChat.Web --output-dir Persistence/Migrations
}
dotnet ef database update --project src/LinkedInChat.Infrastructure --startup-project src/LinkedInChat.Web --connection $migrateConn

Write-Host 'Granting least-privilege access' -ForegroundColor Cyan
Run-Sql $Database @"
GRANT CONNECT ON DATABASE $Database TO app_rw, report_ro;
GRANT USAGE ON SCHEMA public TO app_rw, report_ro;
GRANT SELECT, INSERT, UPDATE ON ALL TABLES IN SCHEMA public TO app_rw;
GRANT SELECT ON ALL TABLES IN SCHEMA public TO report_ro;
ALTER DEFAULT PRIVILEGES FOR ROLE app_migrate IN SCHEMA public GRANT SELECT, INSERT, UPDATE ON TABLES TO app_rw;
ALTER DEFAULT PRIVILEGES FOR ROLE app_migrate IN SCHEMA public GRANT SELECT ON TABLES TO report_ro;
"@
Write-Host 'Database ready.' -ForegroundColor Green
