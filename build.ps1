<#
.SYNOPSIS
    Builds the Star Platinum mod, stages it in dist\StarPlatinum and deploys it to the game's
    LocalUserPresets folder for local testing.

.EXAMPLE
    .\build.ps1
    .\build.ps1 -GameDir 'D:\SteamLibrary\steamapps\common\Quasimorph'
    .\build.ps1 -NoDeploy
#>
param(
    [string]$GameDir,
    [switch]$NoDeploy,
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'src\StarPlatinum\StarPlatinum.csproj'

function Test-GameDir([string]$dir) {
    return $dir -and (Test-Path (Join-Path $dir 'Quasimorph_Data\Managed\Assembly-CSharp.dll'))
}

function Find-GameDir {
    if ($env:QUASIMORPH_DIR -and (Test-GameDir $env:QUASIMORPH_DIR)) { return $env:QUASIMORPH_DIR }

    foreach ($key in @(
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 2059170',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 2059170')) {
        try {
            $dir = (Get-ItemProperty -Path $key -ErrorAction Stop).InstallLocation
            if (Test-GameDir $dir) { return $dir }
        } catch { }
    }

    # Every Steam library listed in libraryfolders.vdf.
    $steam = $null
    try { $steam = (Get-ItemProperty -Path 'HKCU:\Software\Valve\Steam' -ErrorAction Stop).SteamPath } catch { }
    if ($steam) {
        $libraries = @($steam)
        $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
        if (Test-Path $vdf) {
            foreach ($line in Get-Content $vdf) {
                if ($line -match '"path"\s+"([^"]+)"') { $libraries += ($Matches[1] -replace '\\\\', '\') }
            }
        }
        foreach ($lib in $libraries) {
            $dir = Join-Path $lib 'steamapps\common\Quasimorph'
            if (Test-GameDir $dir) { return $dir }
        }
    }

    # Common GOG / Epic locations.
    foreach ($dir in @('C:\GOG Games\Quasimorph', 'C:\Program Files (x86)\GOG Galaxy\Games\Quasimorph',
                       'C:\Program Files\Epic Games\Quasimorph')) {
        if (Test-GameDir $dir) { return $dir }
    }
    return $null
}

if (-not $GameDir) { $GameDir = Find-GameDir }
if (-not (Test-GameDir $GameDir)) {
    throw "Quasimorph was not found. Pass -GameDir '<folder that contains Quasimorph_Data>' or set QUASIMORPH_DIR."
}
Write-Host "Game: $GameDir"

$deploy = -not $NoDeploy
if ($deploy -and (Get-Process -Name 'Quasimorph' -ErrorAction SilentlyContinue)) {
    throw 'Quasimorph is running and keeps the loaded mod DLL locked. Close the game (or use -NoDeploy) and try again.'
}

& dotnet build $project -c $Configuration "-p:GameDir=$GameDir" "-p:QmDeploy=$($deploy.ToString().ToLower())"
if ($LASTEXITCODE -ne 0) { throw "Build failed (exit code $LASTEXITCODE)." }

Write-Host ''
Write-Host 'Done. Restart Quasimorph fully to load the new build (mods are not hot-reloaded).'
