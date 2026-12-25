param(
    [string]$Configuration = "Release",
    [string]$Game = "D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen",
    [string]$Suite = "s0",
    [switch]$DevBuild,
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
$devValue = if ($DevBuild) { "true" } else { "false" }
& dotnet build $proj -c $Configuration --nologo -p:StorehandDevBuild=$devValue
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }

$out = Join-Path $root "src\Storehand.Game\bin\$Configuration"
foreach ($name in @("Storehand.dll", "Storehand.Core.dll")) {
    if (-not (Test-Path (Join-Path $out $name))) { throw "missing build output: $out\$name" }
}

if ($NoDeploy) { Write-Host "build ok (no deploy, DevBuild=$DevBuild)"; return }

$modDir = Join-Path $Game "Mods\Storehand"
New-Item -ItemType Directory -Force -Path $modDir | Out-Null
Copy-Item (Join-Path $out "Storehand.dll") $modDir -Force
Copy-Item (Join-Path $out "Storehand.Core.dll") $modDir -Force

Copy-Item -LiteralPath (Join-Path $root 'mod\config') -Destination $modDir -Recurse -Force

$manifestName = if ($DevBuild) { "manifest.dev.xml" } else { "manifest.xml" }
Copy-Item (Join-Path $root "mod\$manifestName") (Join-Path $modDir "manifest.xml") -Force

$scriptsDst = Join-Path $modDir "scripts"
$requestPath = Join-Path $modDir "selftest.request"
$donePath = Join-Path $modDir "selftest.request.done"

if ($DevBuild) {
    Copy-Item (Join-Path $root 'tests\Storehand.Game.Tests\Legacy\catalog-750e1b0.json') $modDir -Force
    $scriptsSrc = Join-Path $root "mod\scripts"
    if (Test-Path $scriptsSrc) {
        New-Item -ItemType Directory -Force -Path $scriptsDst | Out-Null
        Copy-Item (Join-Path $scriptsSrc "*.pssh") $scriptsDst -Force
    }

    $reportDir = Join-Path $root "test-results"
    New-Item -ItemType Directory -Force -Path $reportDir | Out-Null

    $request = [ordered]@{
        suite     = $Suite
        reportDir = ($reportDir -replace '\\', '/')
    }
    $request | ConvertTo-Json -Depth 3 | Set-Content -Path $requestPath -Encoding UTF8
}
else {
    $legacy = Join-Path $modDir 'catalog-750e1b0.json'
    if (Test-Path $legacy) { Remove-Item -LiteralPath $legacy }
    # Player build: no dev request, no report directory, no script examples in the mod folder.
    if (Test-Path $requestPath) { Remove-Item $requestPath -Force }
    if (Test-Path $donePath) { Remove-Item $donePath -Force }
    if (Test-Path $scriptsDst) { Remove-Item $scriptsDst -Recurse -Force }
}

Write-Host "deployed -> $modDir (DevBuild=$DevBuild, manifest=$manifestName)"
Get-ChildItem $modDir | Select-Object Name, Length | Format-Table -AutoSize
