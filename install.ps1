$ErrorActionPreference = "Stop"

$ModRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$GameRoot = (Resolve-Path (Join-Path $ModRoot "..\..")).Path

& (Join-Path $ModRoot "build.ps1")
dotnet run --project (Join-Path $ModRoot "Installer\PcDynamicMusicInstaller.csproj") --configuration Release --no-build -- $GameRoot
