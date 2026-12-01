# Snapshot and restore the game's PC save folder around a verification run.
# Play mode in the Editor loads AND autosaves the real slot 0, so every run
# backs the folder up first and restores it byte-for-byte afterwards.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File .claude/skills/verify-a-way-out-there/scripts/saves.ps1 -Action Backup  -RunDir Logs/verify/<run>
#   powershell -NoProfile -ExecutionPolicy Bypass -File .claude/skills/verify-a-way-out-there/scripts/saves.ps1 -Action Restore -RunDir Logs/verify/<run>
#   powershell -NoProfile -ExecutionPolicy Bypass -File .claude/skills/verify-a-way-out-there/scripts/saves.ps1 -Action Status
#
# Backup writes <RunDir>/saves-backup/ (a copy, or a marker file when no saves
# folder existed) plus saves-backup.sha256. Restore puts the folder back exactly,
# then copies the run's own saves to <RunDir>/saves-after-run/ as evidence first.
param(
    [Parameter(Mandatory = $true)][ValidateSet('Backup', 'Restore', 'Status')][string]$Action,
    [string]$RunDir
)
$ErrorActionPreference = 'Stop'
$saves = Join-Path $env:USERPROFILE 'AppData\LocalLow\DefaultCompany\A Way Out There\saves'

function Get-Hashes([string]$dir) {
    if (-not (Test-Path $dir)) { return @() }
    Get-ChildItem $dir -File | Sort-Object Name | ForEach-Object { '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash, $_.Name }
}

if ($Action -eq 'Status') {
    "saves folder: $saves"
    if (Test-Path $saves) { Get-ChildItem $saves -File | Format-Table Name, Length, LastWriteTime -AutoSize | Out-String } else { '(no saves folder)' }
    exit 0
}

if (-not $RunDir) { throw 'RunDir is required for Backup and Restore.' }
$RunDir = [IO.Path]::GetFullPath($RunDir)
$backup = Join-Path $RunDir 'saves-backup'
$hashFile = Join-Path $RunDir 'saves-backup.sha256'
$marker = Join-Path $backup 'NO_SAVES_FOLDER'

if ($Action -eq 'Backup') {
    if (Test-Path $backup) { throw "Backup already exists at $backup. Use a new RunDir; never overwrite a backup." }
    New-Item -ItemType Directory -Force $backup | Out-Null
    if (Test-Path $saves) {
        Copy-Item (Join-Path $saves '*') $backup -Force
        Get-Hashes $saves | Set-Content -Encoding utf8 $hashFile
    } else {
        New-Item -ItemType File $marker | Out-Null
        Set-Content -Encoding utf8 $hashFile ''
    }
    "Backed up $saves -> $backup"
    Get-Content $hashFile
    exit 0
}

# Restore
if (-not (Test-Path $backup)) { throw "No backup at $backup. Nothing restored; the saves folder is untouched." }
$after = Join-Path $RunDir 'saves-after-run'
New-Item -ItemType Directory -Force $after | Out-Null
if (Test-Path $saves) { Copy-Item (Join-Path $saves '*') $after -Force -ErrorAction SilentlyContinue }

if (Test-Path $marker) {
    if (Test-Path $saves) { Remove-Item (Join-Path $saves '*') -Force; Remove-Item $saves -Force }
} else {
    New-Item -ItemType Directory -Force $saves | Out-Null
    Get-ChildItem $saves -File | Remove-Item -Force
    Copy-Item (Join-Path $backup '*') $saves -Force
}

$expected = @(Get-Content $hashFile | Where-Object { $_ -ne '' })
$actual = @(Get-Hashes $saves)
if (($expected -join "`n") -ne ($actual -join "`n")) {
    Write-Error "Restore mismatch. Expected:`n$($expected -join "`n")`nActual:`n$($actual -join "`n")`nThe backup is still at $backup."
    exit 1
}
"Restored $saves from $backup (hashes match). Run's own saves kept in $after."
