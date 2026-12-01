# Print a snippet with its __TOKENS__ filled, ready to pass as Code to Unity_RunCommand.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File .claude/skills/verify-a-way-out-there/scripts/fill.ps1 -Snippet hold-keys -RunDir Logs/verify/<run> -Set LABEL=fly-up,KEYS=W,SECONDS=1.5
#
# -RunDir fills __RUN_DIR__ as an absolute path with forward slashes and creates the folder.
# -Set fills the other tokens (NAME=value pairs, comma separated; use ';' between KEYS values,
#  e.g. KEYS=W;D, which becomes "W,D"). Fails if any __TOKEN__ is left unfilled.
param(
    [Parameter(Mandatory = $true)][string]$Snippet,
    [string]$RunDir,
    [string]$Set = ''
)
$ErrorActionPreference = 'Stop'
$file = Join-Path $PSScriptRoot "..\snippets\$Snippet.cs"
if (-not (Test-Path $file)) { throw "No snippet named '$Snippet' in $(Split-Path $file)." }
$code = Get-Content -Raw $file
if ($RunDir) {
    $abs = [IO.Path]::GetFullPath($RunDir)
    New-Item -ItemType Directory -Force $abs | Out-Null
    $code = $code.Replace('__RUN_DIR__', ($abs -replace '\\', '/'))
}
foreach ($pair in ($Set -split ',' | Where-Object { $_ -ne '' })) {
    $name, $value = $pair -split '=', 2
    $code = $code.Replace("__$($name.Trim())__", $value.Trim().Replace(';', ','))
}
$left = [regex]::Matches($code, '__[A-Z_]+__') | ForEach-Object Value | Sort-Object -Unique
if ($left) { throw "Unfilled tokens: $($left -join ', ')" }
$code
