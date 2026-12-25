param([string]$Game = "D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen")
$ErrorActionPreference = 'Stop'
$mod = Join-Path $Game 'Mods\Storehand'
$root = Join-Path $mod 'config\i18n'
$manifest = Join-Path $root 'index.json'
$direct = Join-Path $root 'providers\item.fields.zh.properties'
$key = Join-Path $root 'providers\item.fields.keys.properties'
$alias = Join-Path $root 'providers\item.fields.zh.alias.properties'
$request = Join-Path $mod 'selftest.request'
$reports = Join-Path (Split-Path $PSScriptRoot) 'test-results'
$latest = Join-Path $reports 'latest.json'
function Get-AssemblyHashes {
    (Get-FileHash "$mod\Storehand*.dll").Hash -join ','
}
function Invoke-CatalogStage($stage) {
    Start-Sleep -Milliseconds 1100
    $previous = (Get-Item $latest).LastWriteTimeUtc
    @{suite="catalog-$stage";reportDir=$reports.Replace('\','/')} | ConvertTo-Json | Set-Content $request -Encoding UTF8
    $until = (Get-Date).AddSeconds(45)
    do {
        Start-Sleep -Milliseconds 500
        if ((Get-Date) -gt $until) { throw "Timeout: $stage" }
    } while ((Test-Path $request) -or (Get-Item $latest).LastWriteTimeUtc -eq $previous)
    $result = Get-Content $latest -Raw -Encoding UTF8 | ConvertFrom-Json
    $result.report
    $result.suites.cases | Format-Table id,ok,detail -Wrap
    if ($result.suites[0].name -ne "catalog-$stage" -or $result.passed -ne 2 -or $result.failed -or (Get-AssemblyHashes) -ne $hash) {
        throw "Failed: $stage"
    }
}
foreach ($file in $key,$alias,$request) {
    if (Test-Path $file) { throw "Already present: $file" }
}
$hash = Get-AssemblyHashes
$indexBytes = [IO.File]::ReadAllBytes($manifest)
$directBytes = [IO.File]::ReadAllBytes($direct)
$index = Get-Content $manifest -Raw -Encoding UTF8 | ConvertFrom-Json
$text = Get-Content $direct -Raw -Encoding UTF8
if ($text -notmatch '(?m)^value=物品价值\r?$' -or !$hash) { throw 'Expected stock dev installation' }
Invoke-CatalogStage original
try {
    [IO.File]::WriteAllText($direct,$text.Replace('value=物品价值','value=测试价格'))
    Invoke-CatalogStage direct
    [IO.File]::WriteAllText($direct,$text.Replace('value=物品价值',''))
    [IO.File]::WriteAllText($key,'value=Mechanic:liquid_water')
    $index.files += 'providers/item.fields.keys.properties'
    $index | ConvertTo-Json -Depth 8 | Set-Content $manifest -Encoding UTF8
    Invoke-CatalogStage key
    [IO.File]::WriteAllText($alias,'value=报价')
    $index.files += 'providers/item.fields.zh.alias.properties'
    $index | ConvertTo-Json -Depth 8 | Set-Content $manifest -Encoding UTF8
    Invoke-CatalogStage alias
} finally {
    [IO.File]::WriteAllBytes($manifest,$indexBytes)
    [IO.File]::WriteAllBytes($direct,$directBytes)
    foreach ($file in $key,$alias) {
        if (Test-Path $file) { Remove-Item -LiteralPath $file }
    }
}
Invoke-CatalogStage original
