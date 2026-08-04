$ErrorActionPreference = "Stop"

$ModRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$GameRoot = (Resolve-Path (Join-Path $ModRoot "..\..")).Path

$Lawn = Join-Path $GameRoot "Lawn.dll"
$Deps = Join-Path $GameRoot "Lawn.deps.json"
$RuntimeConfig = Join-Path $GameRoot "Lawn.runtimeconfig.json"
$LawnExe = Join-Path $GameRoot "Lawn.exe"
$RuntimeMod = Join-Path $GameRoot "PcDynamicMusicMod.dll"
$PatchWorkDir = Join-Path $ModRoot ".patched"
$BackupDir = Join-Path $ModRoot ".backup"

function Get-BackupPath {
  param([string]$Path)
  Join-Path $BackupDir ((Split-Path -Leaf $Path) + ".pcdynamicmusic.bak")
}

function Get-LegacyBackupPath {
  param([string]$Path)
  "$Path.pcdynamicmusic.bak"
}

function Test-Backup {
  param([string]$Path)
  (Test-Path (Get-BackupPath $Path)) -or (Test-Path (Get-LegacyBackupPath $Path))
}

function Restore-BackupIfPresent {
  param([string]$Path)

  $Backup = Get-BackupPath $Path
  if (!(Test-Path $Backup)) {
    $Backup = Get-LegacyBackupPath $Path
  }

  if (Test-Path $Backup) {
    Copy-Item -Force $Backup $Path
    Write-Host "Restored $Path"
  }
}

function Remove-BackupIfPresent {
  param([string]$Path)
  Remove-Item -Force -ErrorAction SilentlyContinue (Get-BackupPath $Path)
  Remove-Item -Force -ErrorAction SilentlyContinue (Get-LegacyBackupPath $Path)
}

$SingleFileInstall = Test-Backup $LawnExe
$HasBackup = (Test-Backup $Lawn) -or (Test-Backup $Deps) -or (Test-Backup $RuntimeConfig) -or (Test-Backup $LawnExe)

if (!$HasBackup -and !(Test-Path $RuntimeMod) -and !(Test-Path $PatchWorkDir)) {
  throw "PcDynamicMusicMod install artifacts not found."
}

Restore-BackupIfPresent $Lawn
Restore-BackupIfPresent $Deps
Restore-BackupIfPresent $RuntimeConfig
Restore-BackupIfPresent $LawnExe

Remove-Item -Force -ErrorAction SilentlyContinue $RuntimeMod
Write-Host "Removed $RuntimeMod"

if ($SingleFileInstall) {
  Remove-Item -Force -ErrorAction SilentlyContinue $Lawn
  Remove-Item -Force -ErrorAction SilentlyContinue $Deps
  Remove-Item -Force -ErrorAction SilentlyContinue $RuntimeConfig
  Write-Host "Removed extracted Lawn.dll, Lawn.deps.json, and Lawn.runtimeconfig.json"
}

if (Test-Path $PatchWorkDir) {
  Remove-Item -LiteralPath $PatchWorkDir -Recurse -Force
  Write-Host "Removed $PatchWorkDir"
}

Remove-BackupIfPresent $Lawn
Remove-BackupIfPresent $Deps
Remove-BackupIfPresent $RuntimeConfig
Remove-BackupIfPresent $LawnExe

if (Test-Path $BackupDir) {
  $Remaining = @(Get-ChildItem -LiteralPath $BackupDir -Force)
  if ($Remaining.Count -eq 0) {
    Remove-Item -LiteralPath $BackupDir -Force
    Write-Host "Removed $BackupDir"
  }
}

Write-Host "Uninstalled PcDynamicMusicMod."
