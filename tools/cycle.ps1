param(
    [string]$Game = "D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen",
    [string]$Configuration = "Release",
    [string]$Suite = "s0",
    [switch]$DevBuild,
    [switch]$NoLaunch,
    [string]$AppId = "4348910"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

# 1. stop the game (ignore if not running)
$running = Get-Process "Probably Stolen" -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "cycle: stopping Probably Stolen..."
    $running | Stop-Process -Force
    Start-Sleep -Milliseconds 1500
} else {
    Write-Host "cycle: game not running"
}

# 2. build + install (deploy.ps1 builds inside, throws on failure)
Write-Host ("cycle: building/deploying (DevBuild=" + [bool]$DevBuild + ")...")
& (Join-Path $PSScriptRoot "deploy.ps1") -Game $Game -Configuration $Configuration -Suite $Suite -DevBuild:$DevBuild

if ($NoLaunch) {
    Write-Host "cycle: done (launch skipped)"
    exit 0
}

# 3. launch through Steam so the app id/overlay/workshop state is correct
$steam = $null
try {
    $steam = (Get-ItemProperty "HKCU:\Software\Valve\Steam" -ErrorAction Stop).SteamExe
} catch { }
if (-not $steam -or -not (Test-Path $steam)) {
    $steam = "D:\Program Files (x86)\Steam\Steam.exe"
}
if (-not (Test-Path $steam)) {
    throw "Steam.exe not found; pass -Game or start the game manually"
}

Write-Host ("cycle: launching app " + $AppId + " via " + $steam)
Start-Process $steam -ArgumentList "-applaunch", $AppId
Write-Host "cycle: done"
