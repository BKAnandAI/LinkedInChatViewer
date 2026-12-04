<#
 PreToolUse hook. Claude Code sends the tool call as JSON on stdin.
 Exit code 2 blocks the call and shows the message on stderr to Claude.
#>
$ErrorActionPreference = 'Stop'
$payload = [Console]::In.ReadToEnd() | ConvertFrom-Json
$tool    = $payload.tool_name
$input_  = $payload.tool_input

function Block([string]$reason) {
    [Console]::Error.WriteLine("Blocked by validate-change.ps1: $reason")
    exit 2
}

# 1. Never touch secret files.
$file = $input_.file_path
if ($file -and $file -match '(?i)(\.env($|\.)|[\\/]secrets[\\/]|appsettings\.Production\.json|\.pfx$|\.pem$|\.key$)') {
    Block "'$file' is a secret or production configuration file."
}

# 2. Never write what looks like a hard-coded secret.
$content = @($input_.content, $input_.new_string, $input_.new_str) | Where-Object { $_ } | Out-String
if ($content -match '(?i)(api[_-]?key|password|pwd|secret|token)["'']?\s*[:=]\s*["''][A-Za-z0-9/+_\-=]{16,}["'']') {
    Block 'content looks like a hard-coded secret. Use configuration (user-secrets locally, Key Vault in Azure).'
}

# 3. Dangerous shell commands.
if ($tool -eq 'Bash') {
    $cmd = [string]$input_.command
    if ($cmd -match '(?i)(git\s+push|--force|rm\s+-rf|DROP\s+(DATABASE|TABLE)|TRUNCATE\s+TABLE|Invoke-WebRequest|\bcurl\b|\bwget\b)') {
        Block "command not allowed in this project: $cmd"
    }
}

exit 0
