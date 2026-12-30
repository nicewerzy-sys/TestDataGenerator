# Windows PowerShell 5.1 example; no deletion or disk-full override.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$Exe,
    [Parameter(Mandatory=$true)][string]$Parent,
    [ValidateRange(1,2147483647)][int]$Count = 100,
    [ValidateRange(1,9223372036854775807)][long]$MinBytes = 4096,
    [ValidateRange(1,9223372036854775807)][long]$MaxBytes = 65536,
    [int]$Seed = 42
)
$ErrorActionPreference = 'Stop'
if ($MaxBytes -lt $MinBytes) { throw 'MaxBytes must be >= MinBytes' }
$Exe = (Get-Item -LiteralPath $Exe).FullName
if (-not (Test-Path -LiteralPath $Exe -PathType Leaf)) { throw 'Executable not found' }
$parentItem = Get-Item -LiteralPath $Parent
if (-not $parentItem.PSIsContainer -or $parentItem.PSProvider.Name -ne 'FileSystem') {
    throw 'Parent must be an existing filesystem directory'
}
$id = [guid]::NewGuid().ToString('N')
$output = Join-Path $parentItem.FullName "TDG-$id"
$config = Join-Path ([IO.Path]::GetTempPath()) "TDG-$id.json"
$job = @{
    output = $output
    seed = $Seed
    groups = @(@{
        count = $Count
        min = $MinBytes
        max = $MaxBytes
        content = 'Random'
        tree = 'Branch'
        unicode = $true
        boundary = $false
    })
}
[IO.File]::WriteAllText($config, ($job | ConvertTo-Json -Depth 6), [Text.UTF8Encoding]::new($false))
Write-Host "Scenario: $config"
Write-Host "Output: $output"
& $Exe preview $config
$code = $LASTEXITCODE
if ($code -ne 0) { throw "Preview failed: $code" }
$sw = [Diagnostics.Stopwatch]::StartNew()
try {
    # Native invocation; if a low-space prompt appears, decline it.
    & $Exe generate $config
    $code = $LASTEXITCODE
} finally {
    $sw.Stop()
}
if ($code -ne 0) { throw "Generation failed: $code" }
$data = Join-Path $output "data"
$stats = Get-ChildItem -LiteralPath $data -Recurse -File -Force | Measure-Object -Property Length -Sum
if ($stats.Count -ne $Count) { throw "Unexpected file count: $($stats.Count)" }
[PSCustomObject]@{
    Data = $data
    Scenario = $config
    Files = $stats.Count
    Bytes = [long]$stats.Sum
    GiB = [math]::Round($stats.Sum / 1GB, 3)
    ExternalSeconds = [math]::Round($sw.Elapsed.TotalSeconds, 3)
}
