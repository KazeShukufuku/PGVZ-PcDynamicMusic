$ErrorActionPreference = "Stop"

$ModRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$GameRoot = (Resolve-Path (Join-Path $ModRoot "..\..")).Path

$Lawn = Join-Path $GameRoot "Lawn.dll"
$Backup = "$Lawn.pcdynamicmusic.bak"
$Deps = Join-Path $GameRoot "Lawn.deps.json"
$DepsBackup = "$Deps.pcdynamicmusic.bak"
$RuntimeConfig = Join-Path $GameRoot "Lawn.runtimeconfig.json"
$RuntimeConfigBackup = "$RuntimeConfig.pcdynamicmusic.bak"
$LawnExe = Join-Path $GameRoot "Lawn.exe"
$ExeBackup = "$LawnExe.pcdynamicmusic.bak"
$SingleFileInstall = Test-Path $ExeBackup

if (!(Test-Path $Backup) -and !(Test-Path $DepsBackup) -and !(Test-Path $RuntimeConfigBackup) -and !(Test-Path $ExeBackup)) {
  throw "Backup not found."
}

if (Test-Path $Backup) {
  Copy-Item -Force $Backup $Lawn
  Write-Host "Restored $Lawn"
}

if (Test-Path $DepsBackup) {
  Copy-Item -Force $DepsBackup $Deps
  Write-Host "Restored $Deps"
}

if (Test-Path $RuntimeConfigBackup) {
  Copy-Item -Force $RuntimeConfigBackup $RuntimeConfig
  Write-Host "Restored $RuntimeConfig"
}

if (Test-Path $ExeBackup) {
  Copy-Item -Force $ExeBackup $LawnExe
  Write-Host "Restored $LawnExe"
}

Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $GameRoot "PcDynamicMusicMod.dll")

if ($SingleFileInstall) {
  Remove-Item -Force -ErrorAction SilentlyContinue $Lawn
  Remove-Item -Force -ErrorAction SilentlyContinue $Deps
  Remove-Item -Force -ErrorAction SilentlyContinue $RuntimeConfig
  Write-Host "Removed extracted Lawn.dll, Lawn.deps.json, and Lawn.runtimeconfig.json"
}

Remove-Item -Force -ErrorAction SilentlyContinue $Backup
Remove-Item -Force -ErrorAction SilentlyContinue $DepsBackup
Remove-Item -Force -ErrorAction SilentlyContinue $RuntimeConfigBackup
Remove-Item -Force -ErrorAction SilentlyContinue $ExeBackup
Write-Host "Removed PcDynamicMusic backup files"
