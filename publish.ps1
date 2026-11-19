<#
.SYNOPSIS
    Pravi izdanje VuknamP-a (korak 32): self-contained, jedan VuknamP.exe za 64-bitni Windows, bez instalacije .NET-a.

.DESCRIPTION
    U folderu artifacts\release nastaju:
      VuknamP-<verzija>-win-x64\            program (VuknamP.exe, TagLibSharp.dll, VisHost\VuknamP.VisHost.exe, README, licence);
                                            prekopira se gde god, a program sam pravi prečice u Start meniju i na desktopu
      VuknamP-<verzija>-win-x64.zip         obično izdanje: podaci u %LOCALAPPDATA%\VuknamP
      VuknamP-<verzija>-win-x64-portable.zip prenosivo izdanje: sa fajlom VuknamP.portable, podaci pored programa (USB)
    Testovi se pokreću pre izdanja, osim uz -SkipTests.

.EXAMPLE
    .\publish.ps1
    .\publish.ps1 -SkipTests
#>
[CmdletBinding()]
param(
    [string] $Configuration = 'Release',
    [string] $Runtime = 'win-x64',
    [switch] $SkipTests
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$project = Join-Path $root 'VuknamP.UI\VuknamP.UI.csproj'
$release = Join-Path $root 'artifacts\release'
$build = Join-Path $root 'artifacts\publish-build'

function Invoke-Dotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($args -join ' ') nije uspeo (izlazni kod $LASTEXITCODE)."
    }
}

if (-not $SkipTests) {
    Write-Host 'Testovi...'
    Invoke-Dotnet test (Join-Path $root 'VuknamP.slnx') -c $Configuration --artifacts-path $build
}

# Verzija iz Directory.Build.props (ista koju program upisuje u log).
[xml] $props = Get-Content (Join-Path $root 'Directory.Build.props') -Raw
$version = ($props.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ }) | Select-Object -First 1
if (-not $version) {
    throw 'Directory.Build.props nema <Version>.'
}

$name = "VuknamP-$version-$Runtime"
$output = Join-Path $release $name
if (Test-Path $output) {
    Remove-Item $output -Recurse -Force
}

Write-Host "Izdanje $name..."
Invoke-Dotnet publish $project -c $Configuration -r $Runtime -o $output --artifacts-path $build -p:DebugType=none -p:DebugSymbols=false

# Pomoćni program za Winamp vizualizacione dodatke: 32-bitni (dodaci su 32-bitni), self-contained, jedan exe u
# podfolderu VisHost, pa radi i bez 32-bitnog .NET-a na računaru.
$visHost = Join-Path $root 'VuknamP.VisHost\VuknamP.VisHost.csproj'
Invoke-Dotnet publish $visHost -c $Configuration -r win-x86 --self-contained -o (Join-Path $output 'VisHost') --artifacts-path $build `
    -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:SatelliteResourceLanguages=en -p:DebugType=none -p:DebugSymbols=false

# Licenca biblioteke koja ostaje poseban DLL (LGPL-2.1 traži da korisnik može da je zameni).
$notice = @"
VuknamP $version

Programs and libraries included:
  - .NET runtime and Windows Forms (MIT License, (c) .NET Foundation and contributors), inside VuknamP.exe
  - NAudio (MIT License, (c) Mark Heath and contributors), inside VuknamP.exe
  - TagLibSharp (LGPL-2.1, https://github.com/mono/taglib-sharp), the separate file TagLibSharp.dll.
    You may replace TagLibSharp.dll with a compatible build of the library.

Visualization (Ctrl+Shift+K): VisHost\VuknamP.VisHost.exe runs the Winamp visualization plug-ins (MilkDrop 2, AVS,
G-Force...) of the Winamp installed on this computer. The plug-ins are not included; Winamp must be installed.

Downloaded only when needed, into the "tools" folder of the data folder:
  - yt-dlp (Unlicense), Deno (MIT License)

Portable mode: if a file named VuknamP.portable is next to VuknamP.exe, settings, playlists, cache and logs are
kept in this folder instead of %LOCALAPPDATA%\VuknamP.
"@
Set-Content -Path (Join-Path $output 'THIRD-PARTY-NOTICES.txt') -Value $notice -Encoding utf8

# Program se ne instalira: folder se prekopira, a VuknamP sam pravi prečice (Start meni i desktop).
$readme = @"
VuknamP $version

No installation is needed. Copy this whole folder wherever you like (for example C:\Programs\VuknamP, or a USB
stick) and start VuknamP.exe.

The first time it starts, VuknamP adds itself to the Start menu, so pressing the Windows key and typing "vuknamp"
finds it, and puts a VuknamP shortcut on the desktop. Both can be turned off in Preferences > Windows.
If you move the folder later, start VuknamP.exe once from the new place and the shortcuts are fixed.

Settings, playlists and the cache are kept in %LOCALAPPDATA%\VuknamP. With a file named VuknamP.portable next to
VuknamP.exe (the portable zip has it), they are kept in this folder instead.

To remove VuknamP: turn off both shortcuts in Preferences > Windows (or delete them), close VuknamP, delete this
folder and, if you want, %LOCALAPPDATA%\VuknamP.
"@
Set-Content -Path (Join-Path $output 'README.txt') -Value $readme -Encoding utf8

$zip = Join-Path $release "$name.zip"
$portableZip = Join-Path $release "$name-portable.zip"
Remove-Item $zip, $portableZip -ErrorAction SilentlyContinue

Compress-Archive -Path (Join-Path $output '*') -DestinationPath $zip

# Prenosivo: isti fajlovi u folderu VuknamP, uz prazan VuknamP.portable.
$portableStage = Join-Path $build 'portable\VuknamP'
if (Test-Path (Split-Path $portableStage)) {
    Remove-Item (Split-Path $portableStage) -Recurse -Force
}
New-Item -ItemType Directory -Force $portableStage | Out-Null
Copy-Item -Path (Join-Path $output '*') -Destination $portableStage -Recurse
New-Item -ItemType File -Path (Join-Path $portableStage 'VuknamP.portable') | Out-Null
Compress-Archive -Path $portableStage -DestinationPath $portableZip

$exe = Get-Item (Join-Path $output 'VuknamP.exe')
Write-Host ''
Write-Host ("VuknamP.exe: {0:N1} MB" -f ($exe.Length / 1MB))
Write-Host "Obično:     $zip"
Write-Host "Prenosivo:  $portableZip"
