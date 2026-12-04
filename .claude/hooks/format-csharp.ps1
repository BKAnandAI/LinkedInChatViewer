<#
 PostToolUse hook. After Claude edits a .cs file, apply whitespace formatting to that file only.
 Never fails the session: formatting problems are reported but do not block.
#>
$payload = [Console]::In.ReadToEnd() | ConvertFrom-Json
$file = $payload.tool_input.file_path

if ($file -and $file -like '*.cs' -and (Test-Path $file)) {
    $root = if ($env:CLAUDE_PROJECT_DIR) { $env:CLAUDE_PROJECT_DIR } else { (Get-Location).Path }
    Push-Location $root
    try {
        dotnet format whitespace LinkedInChat.sln --include $file --no-restore 2>&1 | Out-Null
    } catch {
        [Console]::Error.WriteLine("format-csharp.ps1: $($_.Exception.Message)")
    } finally {
        Pop-Location
    }
}
exit 0
