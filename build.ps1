$ErrorActionPreference = "Stop"

$ModRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$GameRoot = (Resolve-Path (Join-Path $ModRoot "..\..")).Path
$DotnetRoot = Split-Path -Parent (Get-Command dotnet).Source
$SdkDir = Join-Path $DotnetRoot "sdk\10.0.302"
$Csc = Join-Path $SdkDir "Roslyn\bincore\csc.dll"
$OutDir = Join-Path $ModRoot "bin"
$OutDll = Join-Path $OutDir "PcDynamicMusicMod.dll"
$NuGetConfig = Join-Path $ModRoot "NuGet.Config"

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $ModRoot ".dotnet_home") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $ModRoot ".nuget") | Out-Null

$env:DOTNET_CLI_HOME = Join-Path $ModRoot ".dotnet_home"
$env:NUGET_PACKAGES = Join-Path $ModRoot ".nuget"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

$Refs = @(
  "System.Private.CoreLib.dll",
  "System.Runtime.dll",
  "System.Console.dll",
  "System.Runtime.InteropServices.dll",
  "System.Runtime.InteropServices.RuntimeInformation.dll",
  "System.Collections.dll",
  "System.IO.FileSystem.dll",
  "System.Linq.dll",
  "netstandard.dll",
  "Lawn.dll"
) | ForEach-Object { "/r:" + (Join-Path $GameRoot $_) }

dotnet $Csc `
  /noconfig `
  /nostdlib+ `
  /target:library `
  /langversion:10 `
  /nullable:enable `
  /optimize+ `
  /out:$OutDll `
  $Refs `
  (Join-Path $ModRoot "src\PcDynamicMusicMod.cs")

if ($LASTEXITCODE -ne 0) {
  throw "PcDynamicMusicMod compilation failed."
}

dotnet build `
  (Join-Path $ModRoot "Installer\PcDynamicMusicInstaller.csproj") `
  -c Release `
  /p:RestoreConfigFile=$NuGetConfig

if ($LASTEXITCODE -ne 0) {
  throw "Installer compilation failed."
}

Write-Host "Built $OutDll"
