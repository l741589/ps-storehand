# PowerShell 7. Read-only audit of a local localization export, game assembly and saved sample.
param(
    [string]$Managed = 'D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed',
    [string]$Locales = "$PSScriptRoot/exports/game-i18n/json",
    [string]$Sample = "$PSScriptRoot/../.tmp/roots/details.json"
)
$ErrorActionPreference = 'Stop'
Add-Type -Path "$PSScriptRoot/Dump/DseCecil.dll"
$game = [DseCecil.AssemblyDefinition]::ReadAssembly((Join-Path $Managed 'Assembly-CSharp.dll'))
$tables = @{}
foreach ($file in Get-ChildItem $Locales -Filter '*.json') {
    $data = Get-Content -Raw $file.FullName | ConvertFrom-Json -AsHashtable
    $tables[$file.BaseName] = $data.tables.Mechanic
}
$zh = $tables.zh
$sampleData = Get-Content -Raw $Sample | ConvertFrom-Json -AsHashtable
$items = @($sampleData.roots.Values.items | Sort-Object nativeUniqueId -Unique)
$entries = $items.tags.entries
$tagNames = @($entries | Where-Object enabled | ForEach-Object key | Sort-Object -Unique -CaseSensitive)
$types = @($items.itemTypes | Sort-Object -Unique -CaseSensitive)
$keys = @($zh.Keys -cmatch '^type_' | Sort-Object)
$shared = @($keys | Where-Object { $_.Substring(5).ToUpperInvariant() -cin $tagNames })
$unknown = @($types | Where-Object { !$zh.Contains('type_' + $_.ToLowerInvariant()) })
if ($unknown.Count) { Write-Warning "无中文类型键：$unknown" }
$features = foreach ($name in 'ItemFeatureList','MachineFridge','GutterflowPelletHelper') {
    foreach ($method in $game.MainModule.GetType($name).Methods) {
        if (!$method.HasBody) { continue }
        $il = $method.Body.Instructions
        $ids = @(for ($j=1; $j -lt $il.Count; $j++) {
            if ($il[$j].Operand.Name -eq 'set_identifier' -and $il[$j-1].OpCode.Name -eq 'ldstr') {
                $il[$j-1].Operand
            }
        })
        $refs = @($il | Where-Object { $_.OpCode.Name -eq 'ldstr' -and $_.Operand -match '^item_feature_(?!category_)' } |
            ForEach-Object Operand | Sort-Object -Unique)
        if ($ids.Count -ne 1) { continue }
        foreach ($key in $refs) {
            [pscustomobject]@{ Id=$ids[0]; Key=$key; Label=$zh[$key]; Dynamic=($refs.Count -gt 1); Source="$name.$($method.Name)" }
        }
    }
}
$commonTypes = @($keys | Where-Object { $_.Substring(5).ToUpperInvariant() -cin $types })
$conflicts = @($items | Where-Object {
    $enabled = $_.tags.entries | Where-Object enabled | ForEach-Object key
    ('CONTRABAND' -cin $enabled) -ne ('CONTRABAND_ITEM_TAG' -cin $enabled)
})
function Get-MissingLocales($Key) {
    $absent = @($tables.Keys | Where-Object { [string]::IsNullOrWhiteSpace($tables[$_][$Key]) } | Sort-Object)
    if ($absent.Count) { return $absent -join ', ' }
    return '—'
}
'# 游戏译名探测附表'
''
'由 tools/ProbeFieldNames.ps1 生成。运行依赖本机游戏、语言导出和物品样本。仅记录资源与代码证据，采用范围见 [探测报告](FIELD_I18N_AUDIT.md)。'
''
"样本游戏版本 $($sampleData.world.gameVersion)，按 nativeUniqueId 去重后 $($items.Count) 件，$($types.Count) 种物品类型，$($tagNames.Count) 种启用标签。共检查 $($tables.Count) 份语言表。"
''
"样本有 $($commonTypes.Count) 个类型能找到中文键。按启用标签检查，CONTRABAND 与 CONTRABAND_ITEM_TAG 的命中差异为 $($conflicts.Count) 件。"
''
'## 类型及同名标签'
''
"中文表中有 $($keys.Count) 个 type_ 键，其中 $($shared.Count) 个后缀转大写后与样本启用标签同名。未见只表示样本未覆盖。导出缺译仅指本地导出表无文本。"
''
'| Mechanic 键 | 中文原文 | 样本类型 | 样本标签 | 导出缺译 |'
'|---|---|---|---|---|'
foreach ($key in $keys) {
    $id = $key.Substring(5).ToUpperInvariant()
    $asType = if ($id -cin $types) { '有' } else { '未见' }
    $asTag = if ($id -cin $tagNames) { '有' } else { '未见' }
    "| $key | $($zh[$key]) | $asType | $asTag | $(Get-MissingLocales $key) |"
}
''
'## 特性 ID 与显示键'
''
"提取 $(@($features.Id | Sort-Object -Unique -CaseSensitive).Count) 个 ID，共 $($features.Count) 组 ID 与显示键。"
''
'提取同一方法内向 set_identifier 直接传入单个字符串常量且引用 item_feature_* 非类别键的候选。多键表示同一方法存在多个译名；同名表示反查会命中多个候选 ID。未包含动态生成的 ID，单一候选仍须按生效语言检查冲突。'
''
'| ID | Mechanic 键 | 中文原文 | 反查 | 来源方法 | 导出缺译 |'
'|---|---|---|---|---|---|'
foreach ($f in $features | Sort-Object Key,Id) {
    $others = @($features | Where-Object { $_.Label -eq $f.Label -and $_.Id -cne $f.Id })
    $status = if ($f.Dynamic) { '多键' } elseif ($others.Count) { '同名' } else { '单一候选' }
    "| $($f.Id) | $($f.Key) | $($f.Label) | $status | $($f.Source) | $(Get-MissingLocales $f.Key) |"
}
''
'## 违禁等级'
''
'| 数值 | 原始字符串 | 物品数 |'
'|---|---|---|'
$entries | Where-Object { $_.key -eq 'CONTRABAND_LEVEL' -and $_.enabled } | Group-Object int,string | Sort-Object Name | ForEach-Object {
    "| $($_.Group[0].int) | $($_.Group[0].string) | $($_.Count) |"
}
$game.Dispose()
