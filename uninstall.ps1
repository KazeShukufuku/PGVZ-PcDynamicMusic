$ErrorActionPreference = "Stop"

$ModRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$GameRoot = (Resolve-Path (Join-Path $ModRoot "..\..")).Path
$Lawn = Join-Path $GameRoot "Lawn.dll"
$Backup = "$Lawn.pcdynamicmusic.bak"
$Deps = Join-Path $GameRoot "Lawn.deps.json"
$DepsBackup = "$Deps.pcdynamicmusic.bak"

if (!(Test-Path $Backup)) {
  throw "Backup not found: $Backup"
}

Copy-Item -Force $Backup $Lawn
if (Test-Path $DepsBackup) {
  Copy-Item -Force $DepsBackup $Deps
}
Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $GameRoot "PcDynamicMusicMod.dll")
Write-Host "Restored $Lawn"
