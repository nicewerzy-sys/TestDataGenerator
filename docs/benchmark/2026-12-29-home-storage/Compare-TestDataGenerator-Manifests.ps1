#requires -Version 5.1
<#
.SYNOPSIS
    One-shot comparison and structural validation of all TestDataGenerator
    benchmark manifests from the 29 December 2026 home-storage tests.
.DESCRIPTION
    Validates all ten expected JSONL manifests, then compares path + size +
    SHA-256 across equivalent 10k and 100k datasets. Manifest-only: generated
    files on the tested drives are not opened or re-hashed.
    PowerShell 5.1 compatible.
#>
[CmdletBinding()]
param(
    [string]$ManifestDirectory,
    [string]$OutputPath
)

if ([string]::IsNullOrWhiteSpace($ManifestDirectory)) {
    $ManifestDirectory = Join-Path $env:LOCALAPPDATA 'TestDataGenerator\Manifests'
}
if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path (Get-Location) ("Manifest-Comparison-{0}.txt" -f (Get-Date -Format 'yyyyMMdd-HHmmss'))
}

$ErrorActionPreference = 'Stop'
$script:ReportLines = New-Object 'System.Collections.Generic.List[string]'

function Add-ReportLine {
    param([AllowEmptyString()][string]$Text = '')
    $script:ReportLines.Add($Text)
}
function Format-Bytes {
    param([long]$Bytes)
    if ($Bytes -ge 1GB) { return ('{0:N3} GiB' -f ($Bytes / 1GB)) }
    if ($Bytes -ge 1MB) { return ('{0:N3} MiB' -f ($Bytes / 1MB)) }
    if ($Bytes -ge 1KB) { return ('{0:N3} KiB' -f ($Bytes / 1KB)) }
    return ('{0} bytes' -f $Bytes)
}
function Get-PropertyValue {
    param([object]$Object,[string]$Name)
    if ($null -eq $Object) { return $null }
    $property = $Object.PSObject.Properties[$Name]
    if ($null -eq $property) { return $null }
    return $property.Value
}
function Get-ManifestHeaderDescription {
    param([object]$Header)
    $version = Get-PropertyValue $Header 'version'
    $algorithm = Get-PropertyValue $Header 'algorithm'
    $settings = Get-PropertyValue $Header 'settings'
    $job = Get-PropertyValue $Header 'job'
    $settingsText = '(not present)'
    if ($null -ne $settings) { $settingsText = ConvertTo-Json -InputObject $settings -Depth 30 -Compress }
    $jobText = '(not present)'
    if ($null -ne $job) { $jobText = ConvertTo-Json -InputObject $job -Depth 30 -Compress }
    $versionText = '(not present)'
    if ($null -ne $version) { $versionText = [string]$version }
    $algorithmText = '(not present)'
    if ($null -ne $algorithm) { $algorithmText = [string]$algorithm }
    [pscustomobject]@{ Version=$versionText; Algorithm=$algorithmText; Settings=$settingsText; Job=$jobText }
}
function Read-And-ValidateManifest {
    param([string]$Path,[string]$RunId,[string]$Device,[int]$ExpectedFiles)

    $errors = New-Object 'System.Collections.Generic.List[string]'
    $fileMap = @{}
    $header = $null
    $footer = $null
    $fileCount = 0
    [long]$totalBytes = 0
    $lineNumber = 0
    $sawFooter = $false
    $reader = $null

    try {
        $stream = [System.IO.File]::Open($Path,[System.IO.FileMode]::Open,[System.IO.FileAccess]::Read,[System.IO.FileShare]::ReadWrite)
        try {
            if ($stream.Length -eq 0) { $errors.Add('Manifest is empty.') }
            else {
                $stream.Position = $stream.Length - 1
                if ($stream.ReadByte() -ne 10) { $errors.Add('Manifest does not end with LF (unterminated final record).') }
            }
        }
        finally { $stream.Dispose() }

        $reader = [System.IO.StreamReader]::new($Path,[System.Text.Encoding]::UTF8,$true)
        while (($line = $reader.ReadLine()) -ne $null) {
            $lineNumber++
            if ([string]::IsNullOrWhiteSpace($line)) { continue }
            try { $record = ConvertFrom-Json -InputObject $line -ErrorAction Stop }
            catch {
                $errors.Add(("Line {0}: invalid JSON: {1}" -f $lineNumber,$_.Exception.Message))
                continue
            }

            $type = [string](Get-PropertyValue $record 'type')
            if ($sawFooter) {
                $errors.Add(("Line {0}: record found after footer." -f $lineNumber))
                continue
            }

            switch ($type) {
                'header' {
                    if ($null -ne $header) { $errors.Add(("Line {0}: duplicate header." -f $lineNumber)) }
                    elseif ($fileCount -gt 0 -or $null -ne $footer) { $errors.Add(("Line {0}: header is not the first record." -f $lineNumber)) }
                    else { $header = $record }
                }
                'file' {
                    if ($null -eq $header) {
                        $errors.Add(("Line {0}: file record appears before header." -f $lineNumber))
                        continue
                    }
                    $relativePath = [string](Get-PropertyValue $record 'path')
                    $sizeValue = Get-PropertyValue $record 'size'
                    $hashValue = [string](Get-PropertyValue $record 'sha256')
                    if ([string]::IsNullOrWhiteSpace($relativePath)) {
                        $errors.Add(("Line {0}: empty file path." -f $lineNumber)); continue
                    }
                    $normalizedPath = $relativePath.Replace('\','/')
                    if ([System.IO.Path]::IsPathRooted($relativePath) -or
                        $normalizedPath -match '(^|/)\.\.(/|$)' -or
                        $normalizedPath -match '(^|/)\.(/|$)') {
                        $errors.Add(("Line {0}: unsafe relative path: {1}" -f $lineNumber,$relativePath)); continue
                    }
                    [long]$fileSize = 0
                    if (-not [long]::TryParse([string]$sizeValue,[ref]$fileSize) -or $fileSize -lt 0) {
                        $errors.Add(("Line {0}: invalid file size for {1}." -f $lineNumber,$relativePath)); continue
                    }
                    if ($hashValue -notmatch '^[0-9a-fA-F]{64}$') {
                        $errors.Add(("Line {0}: invalid SHA-256 value for {1}." -f $lineNumber,$relativePath)); continue
                    }
                    if ($fileMap.ContainsKey($normalizedPath)) {
                        $errors.Add(("Line {0}: duplicate path (case-insensitive): {1}" -f $lineNumber,$relativePath)); continue
                    }
                    $fileMap[$normalizedPath] = [pscustomobject]@{
                        OriginalPath=$relativePath
                        Size=$fileSize
                        Sha256=$hashValue.ToLowerInvariant()
                    }
                    $fileCount++
                    $totalBytes += $fileSize
                }
                'footer' {
                    if ($null -eq $header) { $errors.Add(("Line {0}: footer appears before header." -f $lineNumber)) }
                    $footer = $record
                    $sawFooter = $true
                }
                default { $errors.Add(("Line {0}: unknown record type '{1}'." -f $lineNumber,$type)) }
            }
        }
    }
    catch { $errors.Add(("Read failure: {0}" -f $_.Exception.Message)) }
    finally { if ($null -ne $reader) { $reader.Dispose() } }

    if ($null -eq $header) { $errors.Add('Header is missing.') }
    elseif ([string](Get-PropertyValue $header 'type') -ne 'header') { $errors.Add('First record is not a header.') }

    if ($null -eq $footer) { $errors.Add('Footer is missing.') }
    else {
        $footerStatus = [string](Get-PropertyValue $footer 'status')
        if ($footerStatus -ne 'complete') { $errors.Add(("Footer status is '{0}', not 'complete'." -f $footerStatus)) }
        $footerFiles = Get-PropertyValue $footer 'files'
        $footerBytes = Get-PropertyValue $footer 'bytes'
        [long]$footerFileCount = -1
        [long]$footerByteCount = -1
        if (-not [long]::TryParse([string]$footerFiles,[ref]$footerFileCount)) { $errors.Add('Footer files field is missing or invalid.') }
        elseif ($footerFileCount -ne $fileCount) { $errors.Add(("Footer file count {0} does not match parsed count {1}." -f $footerFileCount,$fileCount)) }
        if (-not [long]::TryParse([string]$footerBytes,[ref]$footerByteCount)) { $errors.Add('Footer bytes field is missing or invalid.') }
        elseif ($footerByteCount -ne $totalBytes) { $errors.Add(("Footer byte total {0} does not match parsed total {1}." -f $footerByteCount,$totalBytes)) }
    }
    if ($fileCount -ne $ExpectedFiles) { $errors.Add(("Expected {0} files for this run, found {1}." -f $ExpectedFiles,$fileCount)) }

    $headerDescription = $null
    if ($null -ne $header) { $headerDescription = Get-ManifestHeaderDescription $header }
    [pscustomobject]@{
        RunId=$RunId; Device=$Device; Path=$Path; ExpectedFiles=$ExpectedFiles
        FileCount=$fileCount; TotalBytes=$totalBytes; Header=$header; Footer=$footer
        HeaderInfo=$headerDescription; Files=$fileMap; Errors=$errors; Passed=($errors.Count -eq 0)
    }
}
function Compare-ManifestGroup {
    param([string]$GroupName,[object[]]$Runs)
    Add-ReportLine ''
    Add-ReportLine ('=' * 78)
    Add-ReportLine ("DATASET COMPARISON: {0}" -f $GroupName)
    Add-ReportLine ('=' * 78)
    if ($Runs.Count -lt 2) {
        Add-ReportLine 'SKIPPED: fewer than two valid manifests are available.'
        return [pscustomobject]@{Group=$GroupName;Passed=$null;Compared=0;Differences=0}
    }
    $baseline = $Runs[0]
    Add-ReportLine ("Reference: {0} ({1})" -f $baseline.RunId,$baseline.Device)
    Add-ReportLine ("Files: {0:N0}; bytes: {1:N0} ({2})" -f $baseline.FileCount,$baseline.TotalBytes,(Format-Bytes $baseline.TotalBytes))
    $totalDifferences = 0
    $comparedRuns = 0
    foreach ($candidate in ($Runs | Select-Object -Skip 1)) {
        $comparedRuns++
        $differences = New-Object 'System.Collections.Generic.List[string]'
        if ($candidate.FileCount -ne $baseline.FileCount) { $differences.Add(("File count differs: reference={0}, candidate={1}" -f $baseline.FileCount,$candidate.FileCount)) }
        if ($candidate.TotalBytes -ne $baseline.TotalBytes) { $differences.Add(("Byte total differs: reference={0}, candidate={1}" -f $baseline.TotalBytes,$candidate.TotalBytes)) }
        foreach ($key in $baseline.Files.Keys) {
            if (-not $candidate.Files.ContainsKey($key)) {
                $differences.Add(("MISSING in {0}: {1}" -f $candidate.RunId,$baseline.Files[$key].OriginalPath))
                continue
            }
            $left = $baseline.Files[$key]
            $right = $candidate.Files[$key]
            if ($left.OriginalPath -cne $right.OriginalPath) { $differences.Add(("PATH CASE differs: '{0}' vs '{1}'" -f $left.OriginalPath,$right.OriginalPath)) }
            if ($left.Size -ne $right.Size) { $differences.Add(("SIZE differs: {0} (reference={1}, candidate={2})" -f $left.OriginalPath,$left.Size,$right.Size)) }
            if ($left.Sha256 -cne $right.Sha256) { $differences.Add(("SHA256 differs: {0}" -f $left.OriginalPath)) }
        }
        foreach ($key in $candidate.Files.Keys) {
            if (-not $baseline.Files.ContainsKey($key)) { $differences.Add(("EXTRA in {0}: {1}" -f $candidate.RunId,$candidate.Files[$key].OriginalPath)) }
        }
        $totalDifferences += $differences.Count
        if ($differences.Count -eq 0) {
            Add-ReportLine ("PASS: {0} ({1}) matches reference exactly: path + size + SHA-256." -f $candidate.RunId,$candidate.Device)
        }
        else {
            Add-ReportLine ("FAIL: {0} ({1}) has {2} difference(s)." -f $candidate.RunId,$candidate.Device,$differences.Count)
            foreach ($difference in ($differences | Select-Object -First 30)) { Add-ReportLine ("  - {0}" -f $difference) }
            if ($differences.Count -gt 30) { Add-ReportLine ("  ... {0} additional differences omitted from this report section." -f ($differences.Count - 30)) }
        }
    }
    $passed = ($totalDifferences -eq 0)
    Add-ReportLine ''
    Add-ReportLine ("GROUP RESULT: {0}; compared manifests: {1}; differences: {2}" -f $(if ($passed) {'PASS'} else {'FAIL'}),$comparedRuns,$totalDifferences)
    [pscustomobject]@{Group=$GroupName;Passed=$passed;Compared=$comparedRuns;Differences=$totalDifferences}
}

$overallTimer = [System.Diagnostics.Stopwatch]::StartNew()
Add-ReportLine 'TESTDATAGENERATOR — MANIFEST VALIDATION AND CROSS-DRIVE COMPARISON'
Add-ReportLine ("Generated: {0}" -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'))
Add-ReportLine ("Manifest directory: {0}" -f $ManifestDirectory)
Add-ReportLine 'Mode: manifest-only. Generated data files are NOT opened or re-hashed.'
Add-ReportLine ''

$runDefinitions = @(
    [pscustomobject]@{Id='TDG-Home-D0-02';Device='Seagate ST1000DM010 1 TB';Files=10000;Group='10k-all'},
    [pscustomobject]@{Id='TDG-Home-D0-03';Device='Seagate ST1000DM010 1 TB';Files=100000;Group='100k-all'},
    [pscustomobject]@{Id='TDG-Home-D0-04';Device='Seagate ST1000DM010 1 TB (Flush ON)';Files=10000;Group='10k-all'},
    [pscustomobject]@{Id='TDG-Home-D3-01';Device='Samsung SSD 980 1 TB';Files=1000;Group='1k-single'},
    [pscustomobject]@{Id='TDG-Home-D3-02';Device='Samsung SSD 980 1 TB';Files=10000;Group='10k-all'},
    [pscustomobject]@{Id='TDG-Home-D3-03';Device='Samsung SSD 980 1 TB';Files=100000;Group='100k-all'},
    [pscustomobject]@{Id='TDG-Home-D3-04';Device='Samsung SSD 980 1 TB (Flush ON)';Files=10000;Group='10k-all'},
    [pscustomobject]@{Id='TDG-Home-D2-01';Device='ADATA XPG GAMMIX S70 BLADE 512 GB';Files=100000;Group='100k-all'},
    [pscustomobject]@{Id='TDG-Home-D1-01';Device='Seagate ST4000DM004 4 TB';Files=10000;Group='10k-all'},
    [pscustomobject]@{Id='TDG-Home-D1-02';Device='Seagate ST4000DM004 4 TB';Files=100000;Group='100k-all'}
)

$loadedRuns = New-Object 'System.Collections.Generic.List[object]'
$missingRuns = New-Object 'System.Collections.Generic.List[string]'
$failedRuns = New-Object 'System.Collections.Generic.List[string]'
Add-ReportLine 'RUN DISCOVERY AND INDIVIDUAL MANIFEST VALIDATION'
Add-ReportLine ('-' * 78)

if (-not (Test-Path -LiteralPath $ManifestDirectory -PathType Container)) {
    Add-ReportLine ("FATAL: manifest directory does not exist: {0}" -f $ManifestDirectory)
}
else {
    foreach ($definition in $runDefinitions) {
        $matches = @(Get-ChildItem -LiteralPath $ManifestDirectory -Filter ($definition.Id + '-*.jsonl') -File -ErrorAction SilentlyContinue)
        if ($matches.Count -eq 0) {
            $missingRuns.Add($definition.Id)
            Add-ReportLine ("MISSING: {0} — no matching JSONL manifest found." -f $definition.Id)
            continue
        }
        if ($matches.Count -gt 1) {
            $missingRuns.Add($definition.Id)
            Add-ReportLine ("AMBIGUOUS: {0} — found {1} matching manifests; refusing to guess." -f $definition.Id,$matches.Count)
            foreach ($match in $matches) { Add-ReportLine ("  {0}" -f $match.FullName) }
            continue
        }
        $manifestFile = $matches[0]
        Add-ReportLine ''
        Add-ReportLine ("Run: {0}" -f $definition.Id)
        Add-ReportLine ("Device: {0}" -f $definition.Device)
        Add-ReportLine ("Manifest: {0}" -f $manifestFile.Name)
        $result = Read-And-ValidateManifest -Path $manifestFile.FullName -RunId $definition.Id -Device $definition.Device -ExpectedFiles $definition.Files
        if ($null -ne $result.HeaderInfo) {
            Add-ReportLine ("Version: {0}" -f $result.HeaderInfo.Version)
            Add-ReportLine ("Algorithm: {0}" -f $result.HeaderInfo.Algorithm)
            Add-ReportLine ("Header settings: {0}" -f $result.HeaderInfo.Settings)
            Add-ReportLine ("Header job: {0}" -f $result.HeaderInfo.Job)
        }
        $footerElapsed = Get-PropertyValue $result.Footer 'elapsedMs'
        Add-ReportLine ("Parsed files: {0:N0}; total bytes: {1:N0} ({2})" -f $result.FileCount,$result.TotalBytes,(Format-Bytes $result.TotalBytes))
        if ($null -ne $footerElapsed) { Add-ReportLine ("Generator footer elapsedMs: {0}" -f $footerElapsed) }
        if ($result.Passed) {
            Add-ReportLine 'INDIVIDUAL MANIFEST CHECK: PASS'
            $loadedRuns.Add([pscustomobject]@{Definition=$definition;Result=$result})
        }
        else {
            Add-ReportLine ("INDIVIDUAL MANIFEST CHECK: FAIL ({0} issue(s))" -f $result.Errors.Count)
            foreach ($errorText in $result.Errors) { Add-ReportLine ("  ERROR: {0}" -f $errorText) }
            $failedRuns.Add($definition.Id)
        }
    }
}

Add-ReportLine ''
Add-ReportLine ('=' * 78)
Add-ReportLine 'GENERATOR VERSION CONSISTENCY'
Add-ReportLine ('=' * 78)
$versions = @($loadedRuns | ForEach-Object {$_.Result.HeaderInfo.Version} | Sort-Object -Unique)
if ($versions.Count -eq 1 -and $versions[0] -ne '(not present)') {
    Add-ReportLine ("PASS: all loaded manifests report version {0}." -f $versions[0])
}
elseif ($versions.Count -gt 1) {
    Add-ReportLine ("WARNING: multiple versions found: {0}" -f ($versions -join ', '))
}
else {
    Add-ReportLine 'WARNING: version field missing or unavailable in one or more manifests.'
}

$comparisonResults = New-Object 'System.Collections.Generic.List[object]'
foreach ($groupName in @('10k-all','100k-all','1k-single')) {
    $groupRuns = @($loadedRuns | Where-Object {$_.Definition.Group -eq $groupName} | ForEach-Object {$_.Result})
    $comparisonResults.Add((Compare-ManifestGroup -GroupName $groupName -Runs $groupRuns))
}

$overallTimer.Stop()
Add-ReportLine ''
Add-ReportLine ('=' * 78)
Add-ReportLine 'FINAL SUMMARY'
Add-ReportLine ('=' * 78)
Add-ReportLine ("Expected runs: {0}" -f $runDefinitions.Count)
Add-ReportLine ("Manifests loaded and individually valid: {0}" -f $loadedRuns.Count)
Add-ReportLine ("Missing or ambiguous runs: {0}" -f $missingRuns.Count)
Add-ReportLine ("Invalid manifests: {0}" -f $failedRuns.Count)
foreach ($comparison in $comparisonResults) {
    if ($null -eq $comparison.Passed) { Add-ReportLine ("{0}: NOT COMPARED" -f $comparison.Group) }
    elseif ($comparison.Passed) { Add-ReportLine ("{0}: PASS" -f $comparison.Group) }
    else { Add-ReportLine ("{0}: FAIL ({1} difference(s))" -f $comparison.Group,$comparison.Differences) }
}
$allGroupsPassed = @($comparisonResults | Where-Object {$_.Passed -eq $false}).Count -eq 0
$hasComparableGroups = @($comparisonResults | Where-Object {$_.Passed -eq $true}).Count -gt 0
$allExpectedManifestsLoaded = ($loadedRuns.Count -eq $runDefinitions.Count)
$allIndividualPassed = ($failedRuns.Count -eq 0)
if ($allExpectedManifestsLoaded -and $allIndividualPassed -and $allGroupsPassed -and $hasComparableGroups) {
    Add-ReportLine 'OVERALL RESULT: PASS'
}
else {
    Add-ReportLine 'OVERALL RESULT: INCOMPLETE OR FAIL — inspect missing runs and comparison details.'
}
Add-ReportLine ''
Add-ReportLine ("Elapsed script time: {0:N2} seconds" -f $overallTimer.Elapsed.TotalSeconds)
Add-ReportLine ''
Add-ReportLine 'IMPORTANT SCOPE NOTE'
Add-ReportLine 'This script compares manifest records only. It does not read generated files from'
Add-ReportLine 'the tested drives and does not independently re-hash their contents. It verifies'
Add-ReportLine 'that the manifests are structurally valid and that equivalent runs describe'
Add-ReportLine 'identical relative paths, sizes, and SHA-256 values.'
Add-ReportLine 'The earlier per-run physical-file verification results remain separate evidence.'

$outputDirectory = Split-Path -Parent $OutputPath
if (-not [string]::IsNullOrWhiteSpace($outputDirectory) -and -not (Test-Path -LiteralPath $outputDirectory -PathType Container)) {
    New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
}
$script:ReportLines | Set-Content -LiteralPath $OutputPath -Encoding UTF8

Write-Host ''
Write-Host 'Manifest comparison finished.' -ForegroundColor Cyan
Write-Host ("Report: {0}" -f $OutputPath)
Write-Host ("Valid manifests: {0}/{1}" -f $loadedRuns.Count,$runDefinitions.Count)
if ($allExpectedManifestsLoaded -and $allIndividualPassed -and $allGroupsPassed -and $hasComparableGroups) {
    Write-Host 'OVERALL RESULT: PASS' -ForegroundColor Green
}
else {
    Write-Host 'OVERALL RESULT: INCOMPLETE OR FAIL — inspect the text report.' -ForegroundColor Yellow
}
