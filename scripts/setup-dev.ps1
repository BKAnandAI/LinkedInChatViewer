<#
 One-time developer setup. Run from the repository root:  pwsh scripts/setup-dev.ps1
 Checks the SDK, restores tools and packages, and stores local secrets with dotnet user-secrets (outside Git).
#>
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

Write-Host '1. Checking .NET SDK' -ForegroundColor Cyan
$sdk = dotnet --version
if (-not $sdk.StartsWith('8.')) { throw "Need .NET SDK 8.x (global.json). Found $sdk" }

Write-Host '2. Restoring tools and packages' -ForegroundColor Cyan
dotnet tool restore
dotnet restore

Write-Host '3. Local secrets (stored in your user profile, never in Git)' -ForegroundColor Cyan
$apiKey = Read-Host 'Unipile API key (leave empty to skip)'
$dsn    = Read-Host 'Unipile base URL, e.g. https://api1.unipile.com:13111/api/v1 (empty to skip)'
$dbPass = Read-Host 'Local PostgreSQL password for role app_rw (empty to skip)'
foreach ($proj in 'src/LinkedInChat.Web', 'src/LinkedInChat.Worker', 'src/LinkedInChat.Mcp') {
    dotnet user-secrets init --project $proj | Out-Null
    if ($apiKey) { dotnet user-secrets set 'Unipile:ApiKey' $apiKey --project $proj | Out-Null }
    if ($dsn)    { dotnet user-secrets set 'Unipile:BaseUrl' $dsn --project $proj | Out-Null }
    if ($dbPass) { dotnet user-secrets set 'ConnectionStrings:Default' "Host=localhost;Port=5432;Database=linkedinchat;Username=app_rw;Password=$dbPass" --project $proj | Out-Null }
}

Write-Host '4. Building' -ForegroundColor Cyan
dotnet build --no-restore

Write-Host "Done. Next: pwsh scripts/setup-database.ps1" -ForegroundColor Green
