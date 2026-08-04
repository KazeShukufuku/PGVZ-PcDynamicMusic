$ErrorActionPreference = "Stop"

$ModRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$GameRoot = (Resolve-Path (Join-Path $ModRoot "..\..")).Path
$DotnetRoot = Split-Path -Parent (Get-Command dotnet).Source
$OutDir = Join-Path $ModRoot "bin"
$OutDll = Join-Path $OutDir "PcDynamicMusicMod.dll"
$RefDir = Join-Path $ModRoot ".refs"
$NuGetConfig = Join-Path $ModRoot "NuGet.Config"

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
New-Item -ItemType Directory -Force -Path $RefDir | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $ModRoot ".dotnet_home") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $ModRoot ".nuget") | Out-Null

$env:DOTNET_CLI_HOME = Join-Path $ModRoot ".dotnet_home"
$env:NUGET_PACKAGES = Join-Path $ModRoot ".nuget"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

function Get-CscPath {
  $sdks = dotnet --list-sdks | ForEach-Object {
    if ($_ -match '^(?<Version>\S+)\s+\[(?<Path>.+)\]$') {
      [PSCustomObject]@{
        Version = [Version]$Matches.Version.Split('-')[0]
        Path = $Matches.Path
        OriginalVersion = $Matches.Version
      }
    }
  } | Sort-Object Version -Descending

  foreach ($sdk in $sdks) {
    $candidate = Join-Path (Join-Path $sdk.Path $sdk.OriginalVersion) "Roslyn\bincore\csc.dll"
    if (Test-Path $candidate) {
      return $candidate
    }
  }

  throw "Could not find csc.dll under any installed .NET SDK. Install a .NET SDK and make sure dotnet --list-sdks reports it."
}

$Csc = Get-CscPath

function Get-BundleHeaderOffset {
  param([string]$Path)

  $signature = [byte[]]@(
    0x8B, 0x12, 0x02, 0xB9, 0x6A, 0x61, 0x20, 0x38,
    0x72, 0x7B, 0x93, 0x02, 0x14, 0xD7, 0xA0, 0x32,
    0x13, 0xF5, 0xB9, 0xE6, 0xEF, 0xAE, 0x33, 0x18,
    0xEE, 0x3B, 0x2D, 0xCE, 0x24, 0xB3, 0x6A, 0xAE
  )
  $bytes = [IO.File]::ReadAllBytes($Path)

  for ($i = 8; $i -le $bytes.Length - $signature.Length; $i++) {
    $matched = $true
    for ($j = 0; $j -lt $signature.Length; $j++) {
      if ($bytes[$i + $j] -ne $signature[$j]) {
        $matched = $false
        break
      }
    }

    if ($matched) {
      $offset = [BitConverter]::ToInt64($bytes, $i - 8)
      if ($offset -gt 0 -and $offset -lt $bytes.Length) {
        return $offset
      }
    }
  }

  return -1
}

function Copy-ExactBytes {
  param(
    [IO.Stream]$SourceStream,
    [IO.Stream]$TargetStream,
    [Int64]$Length
  )

  $buffer = New-Object byte[] (128 * 1024)
  while ($Length -gt 0) {
    $read = $SourceStream.Read($buffer, 0, [Math]::Min($buffer.Length, $Length))
    if ($read -le 0) {
      throw "Unexpected end of bundle while extracting."
    }

    $TargetStream.Write($buffer, 0, $read)
    $Length -= $read
  }
}

function Extract-BundleEntries {
  param(
    [string]$BundlePath,
    [string]$Destination,
    [string[]]$Names
  )

  $manifestOffset = Get-BundleHeaderOffset $BundlePath
  if ($manifestOffset -lt 0) {
    throw "Could not find a .NET bundle manifest in $BundlePath."
  }

  $wanted = @{}
  foreach ($name in $Names) {
    $wanted[$name] = $true
  }

  $stream = [IO.File]::OpenRead($BundlePath)
  try {
    $reader = [IO.BinaryReader]::new($stream)
    $stream.Position = $manifestOffset
    $major = $reader.ReadUInt32()
    [void]$reader.ReadUInt32()
    $count = $reader.ReadInt32()
    [void]$reader.ReadString()

    if ($major -ge 2) {
      [void]$reader.ReadInt64()
      [void]$reader.ReadInt64()
      [void]$reader.ReadInt64()
      [void]$reader.ReadInt64()
      [void]$reader.ReadUInt64()
    }

    for ($i = 0; $i -lt $count; $i++) {
      $offset = $reader.ReadInt64()
      $size = $reader.ReadInt64()
      $compressedSize = 0
      if ($major -ge 6) {
        $compressedSize = $reader.ReadInt64()
      }
      [void]$reader.ReadByte()
      $relativePath = $reader.ReadString()

      if (!$wanted.ContainsKey($relativePath)) {
        continue
      }
      if ($compressedSize -ne 0) {
        throw "Compressed bundle entries are not supported: $relativePath."
      }

      $target = Join-Path $Destination $relativePath
      $targetDir = Split-Path -Parent $target
      if ($targetDir) {
        New-Item -ItemType Directory -Force -Path $targetDir | Out-Null
      }

      $oldPosition = $stream.Position
      $stream.Position = $offset
      $output = [IO.File]::Create($target)
      try {
        Copy-ExactBytes -SourceStream $stream -TargetStream $output -Length $size
      }
      finally {
        $output.Dispose()
      }
      $stream.Position = $oldPosition
    }
  }
  finally {
    $stream.Dispose()
  }
}

function Get-Net6RefDir {
  $packsRoot = Join-Path $DotnetRoot "packs\Microsoft.NETCore.App.Ref"
  $pack = Get-ChildItem -Directory $packsRoot |
    Where-Object { Test-Path (Join-Path $_.FullName "ref\net6.0") } |
    Sort-Object { [Version]$_.Name } -Descending |
    Select-Object -First 1

  if ($null -eq $pack) {
    throw "Could not find a .NET 6 reference pack under $packsRoot."
  }

  return Join-Path $pack.FullName "ref\net6.0"
}

$LawnRef = Join-Path $GameRoot "Lawn.dll"
if (!(Test-Path $LawnRef)) {
  $BundlePath = Join-Path $GameRoot "Lawn.exe"
  Extract-BundleEntries $BundlePath $RefDir @("Lawn.dll", "MonoMod.RuntimeDetour.dll", "MonoMod.Utils.dll")
  $LawnRef = Join-Path $RefDir "Lawn.dll"
}

if (!(Test-Path $LawnRef)) {
  throw "Could not find or extract Lawn.dll."
}

$Net6RefDir = Get-Net6RefDir
$Refs = @(
  "mscorlib.dll",
  "System.Runtime.dll",
  "System.Console.dll",
  "System.Runtime.InteropServices.dll",
  "System.Runtime.InteropServices.RuntimeInformation.dll",
  "System.Collections.dll",
  "System.IO.FileSystem.dll",
  "System.Linq.dll",
  "System.Linq.Expressions.dll",
  "netstandard.dll"
) | ForEach-Object { "/r:" + (Join-Path $Net6RefDir $_) }
$Refs += "/r:$LawnRef"
$RuntimeDetourRef = Join-Path $RefDir "MonoMod.RuntimeDetour.dll"
if (!(Test-Path $RuntimeDetourRef)) {
  $BundlePath = Join-Path $GameRoot "Lawn.exe"
  Extract-BundleEntries $BundlePath $RefDir @("MonoMod.RuntimeDetour.dll", "MonoMod.Utils.dll")
}
if (!(Test-Path $RuntimeDetourRef)) {
  throw "Could not find or extract MonoMod.RuntimeDetour.dll."
}
$Refs += "/r:$RuntimeDetourRef"
$Sources = Get-ChildItem -Path (Join-Path $ModRoot "src") -Filter "*.cs" |
  ForEach-Object { $_.FullName }

dotnet $Csc `
  /noconfig `
  /nostdlib+ `
  /target:library `
  /langversion:10 `
  /nullable:enable `
  /optimize+ `
  /out:$OutDll `
  $Refs `
  $Sources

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
