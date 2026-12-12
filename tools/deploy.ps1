param(
    [string]$Configuration = "Release",
    [string]$Game = "D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen",
    [string]$Suite = "s0",
    [switch]$NoDeploy
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$managed = Join-Path $Game "Probably Stolen_Data\Managed"
if (-not (Test-Path (Join-Path $managed "Assembly-CSharp.dll"))) {
    throw "Game Managed directory not found: $managed"
}

# MSBuild reads environment variables as properties, which also flow into ProjectReference builds.
$env:GameManaged = $managed

$proj = Join-Path $root "src\Storehand.Game\Storehand.Game.csproj"
& dotnet build $proj -c $Configuration --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }

$out = Join-Path $root "src\Storehand.Game\bin\$Configuration"
foreach ($name in @("Storehand.dll", "Storehand.Core.dll")) {
    if (-not (Test-Path (Join-Path $out $name))) { throw "missing build output: $out\$name" }
}

if ($NoDeploy) { Write-Host "build ok (no deploy)"; return }

$modDir = Join-Path $Game "Mods\Storehand"
New-Item -ItemType Directory -Force -Path $modDir | Out-Null
Copy-Item (Join-Path $out "Storehand.dll") $modDir -Force
Copy-Item (Join-Path $out "Storehand.Core.dll") $modDir -Force
Copy-Item (Join-Path $root "mod\manifest.xml") $modDir -Force

$scriptsSrc = Join-Path $root "mod\scripts"
if (Test-Path $scriptsSrc) {
    $scriptsDst = Join-Path $modDir "scripts"
    New-Item -ItemType Directory -Force -Path $scriptsDst | Out-Null
    Copy-Item (Join-Path $scriptsSrc "*.pssh") $scriptsDst -Force
}

$reportDir = Join-Path $root "test-results"
New-Item -ItemType Directory -Force -Path $reportDir | Out-Null

$request = [ordered]@{
    suite     = $Suite
    reportDir = ($reportDir -replace '\\', '/')
}
$request | ConvertTo-Json -Depth 3 | Set-Content -Path (Join-Path $modDir "selftest.request") -Encoding UTF8

Write-Host "deployed -> $modDir"
Get-ChildItem $modDir | Select-Object Name, Length | Format-Table -AutoSize
