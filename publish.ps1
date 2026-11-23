<#
.SYNOPSIS
    Pravi izdanje VukinamP-a (korak 32): self-contained, jedan VukinamP.exe za 64-bitni Windows, bez instalacije .NET-a.

.DESCRIPTION
    U folderu artifacts\release nastaju:
      VukinamP-<verzija>-Setup.exe           instaler (Inno Setup): čarobnjak, Start meni, desktop, "Uninstall" u Windows
                                            podešavanjima, nadogradnja preko stare verzije; podaci u %LOCALAPPDATA%\VukinamP
      VukinamP-<verzija>-win-x64-portable.zip prenosivo izdanje bez instalacije: sa fajlom VukinamP.portable, podaci pored
                                            programa (USB)
      VukinamP-<verzija>-win-x64\            fajlovi programa od kojih se prave oba (VukinamP.exe, TagLibSharp.dll,
                                            VisHost\VukinamP.VisHost.exe, licence)
    Testovi se pokreću pre izdanja, osim uz -SkipTests. Instaler traži Inno Setup 6 (ISCC.exe); ako ga nema:
      winget install --id JRSoftware.InnoSetup -e --scope user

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
$project = Join-Path $root 'VukinamP.UI\VukinamP.UI.csproj'
$release = Join-Path $root 'artifacts\release'
$build = Join-Path $root 'artifacts\publish-build'

function Invoke-Dotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($args -join ' ') nije uspeo (izlazni kod $LASTEXITCODE)."
    }
}

# ISCC.exe (Inno Setup 6): PATH, pa upis instalacije (za korisnika ili za sve), pa uobičajeni folderi.
function Find-InnoCompiler {
    $command = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue
    if ($command) {
        return $command.Source
    }

    $uninstallKeys = @(
        'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1',
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1')
    $folders = @($uninstallKeys | ForEach-Object { (Get-ItemProperty $_ -ErrorAction SilentlyContinue).InstallLocation }) + @(
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6'))
    foreach ($folder in $folders | Where-Object { $_ }) {
        $candidate = Join-Path $folder 'ISCC.exe'
        if (Test-Path $candidate) {
            return $candidate
        }
    }

    throw 'Inno Setup 6 nije instaliran (ISCC.exe). Instaliraj ga: winget install --id JRSoftware.InnoSetup -e --scope user'
}

$iscc = Find-InnoCompiler

if (-not $SkipTests) {
    Write-Host 'Testovi...'
    Invoke-Dotnet test (Join-Path $root 'VukinamP.slnx') -c $Configuration --artifacts-path $build
}

# Verzija iz Directory.Build.props (ista koju program upisuje u log).
[xml] $props = Get-Content (Join-Path $root 'Directory.Build.props') -Raw
$version = ($props.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ }) | Select-Object -First 1
if (-not $version) {
    throw 'Directory.Build.props nema <Version>.'
}

$name = "VukinamP-$version-$Runtime"
$output = Join-Path $release $name
if (Test-Path $output) {
    Remove-Item $output -Recurse -Force
}

Write-Host "Izdanje $name..."
Invoke-Dotnet publish $project -c $Configuration -r $Runtime -o $output --artifacts-path $build -p:DebugType=none -p:DebugSymbols=false

# Pomoćni program za Winamp vizualizacione dodatke: 32-bitni (dodaci su 32-bitni), self-contained, jedan exe u
# podfolderu VisHost, pa radi i bez 32-bitnog .NET-a na računaru.
$visHost = Join-Path $root 'VukinamP.VisHost\VukinamP.VisHost.csproj'
Invoke-Dotnet publish $visHost -c $Configuration -r win-x86 --self-contained -o (Join-Path $output 'VisHost') --artifacts-path $build `
    -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:SatelliteResourceLanguages=en -p:DebugType=none -p:DebugSymbols=false

# Licenca biblioteke koja ostaje poseban DLL (LGPL-2.1 traži da korisnik može da je zameni).
$notice = @"
VukinamP $version

Programs and libraries included:
  - .NET runtime and Windows Forms (MIT License, (c) .NET Foundation and contributors), inside VukinamP.exe
  - NAudio (MIT License, (c) Mark Heath and contributors), inside VukinamP.exe
  - TagLibSharp (LGPL-2.1, https://github.com/mono/taglib-sharp), the separate file TagLibSharp.dll.
    You may replace TagLibSharp.dll with a compatible build of the library.

Visualization (Ctrl+Shift+K): VisHost\VukinamP.VisHost.exe runs the Winamp visualization plug-ins (MilkDrop 2, AVS,
G-Force...) of the Winamp installed on this computer. The plug-ins are not included; Winamp must be installed.

Downloaded only when needed, into the "tools" folder of the data folder:
  - yt-dlp (Unlicense), Deno (MIT License)

Portable mode: if a file named VukinamP.portable is next to VukinamP.exe, settings, playlists, cache and logs are
kept in this folder instead of %LOCALAPPDATA%\VukinamP.
"@
Set-Content -Path (Join-Path $output 'THIRD-PARTY-NOTICES.txt') -Value $notice -Encoding utf8

$setup = Join-Path $release "VukinamP-$version-Setup.exe"
$portableZip = Join-Path $release "$name-portable.zip"
Remove-Item $setup, $portableZip -ErrorAction SilentlyContinue

# Instaler: Inno Setup prevodi installer\VukinamP.iss nad fajlovima izdanja.
Write-Host 'Instaler...'
& $iscc /Q "/DAppVersion=$version" "/DSourceDir=$output" "/DOutputDir=$release" `
    "/DIconFile=$(Join-Path $root 'VukinamP.UI\VukinamP.ico')" (Join-Path $root 'installer\VukinamP.iss')
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup nije napravio instaler (izlazni kod $LASTEXITCODE)."
}

# Prenosivo: isti fajlovi u folderu VukinamP, uz prazan VukinamP.portable.
$portableStage = Join-Path $build 'portable\VukinamP'
if (Test-Path (Split-Path $portableStage)) {
    Remove-Item (Split-Path $portableStage) -Recurse -Force
}
New-Item -ItemType Directory -Force $portableStage | Out-Null
Copy-Item -Path (Join-Path $output '*') -Destination $portableStage -Recurse
New-Item -ItemType File -Path (Join-Path $portableStage 'VukinamP.portable') | Out-Null
Compress-Archive -Path $portableStage -DestinationPath $portableZip

$exe = Get-Item (Join-Path $output 'VukinamP.exe')
Write-Host ''
Write-Host ("VukinamP.exe: {0:N1} MB" -f ($exe.Length / 1MB))
Write-Host ("Instaler:   {0} ({1:N1} MB)" -f $setup, ((Get-Item $setup).Length / 1MB))
Write-Host "Prenosivo:  $portableZip"
