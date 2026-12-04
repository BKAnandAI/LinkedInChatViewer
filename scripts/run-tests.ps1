<#
 Runs all tests the same way CI does.
   pwsh scripts/run-tests.ps1                      unit + architecture (+ integration without database)
   pwsh scripts/run-tests.ps1 -DbConnection "Host=localhost;Database=linkedinchat_test;Username=postgres;Password=..."
#>
param([string]$DbConnection = '')
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

if ($DbConnection) { $env:LINKEDINCHAT_TEST_DB = $DbConnection }

dotnet build -c Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

dotnet test -c Release --no-build --collect:'XPlat Code Coverage' --results-directory ./coverage
exit $LASTEXITCODE
