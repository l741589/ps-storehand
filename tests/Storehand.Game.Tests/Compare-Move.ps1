param(
    [Parameter(Mandatory)][string] $Reference,
    [Parameter(Mandatory)][string] $Candidate
)

$ErrorActionPreference = 'Stop'

function Read-MoveTrace([string] $Path) {
    $report = Get-Content -LiteralPath $Path -Raw -Encoding UTF8 | ConvertFrom-Json
    $cases = @($report.suites | Where-Object name -eq 'write-diff' |
        ForEach-Object { $_.cases } | Where-Object id -eq 'MoveDiff')
    if ($cases.Count -ne 1 -or !$cases[0].ok -or $cases[0].skipped) {
        throw "Missing or unsuccessful MoveDiff in $Path"
    }
    $lines = $cases[0].detail -split '\r?\n'
    if ($lines.Count -ne 4) { throw "Invalid MoveDiff trace in $Path" }
    return $lines
}

if ((Resolve-Path -LiteralPath $Reference).Path -eq (Resolve-Path -LiteralPath $Candidate).Path) {
    throw 'Choose two distinct run reports.'
}
$a = Read-MoveTrace $Reference
$b = Read-MoveTrace $Candidate
$steps = 'initial inventories', 'selected item and depth', 'statistics', 'final inventories'
for ($i = 0; $i -lt $steps.Count; $i++) {
    if (![string]::Equals($a[$i], $b[$i], [StringComparison]::Ordinal)) {
        throw "Mismatch in $($steps[$i])"
    }
}
Write-Output "MoveDiff passed. $($a[2])"
