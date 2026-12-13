[CmdletBinding()]
param(
    [string]$ProjectPath = (Split-Path $PSScriptRoot -Parent),
    [string]$EvidencePath = (Join-Path (Split-Path $PSScriptRoot -Parent) ('TestResults\EditMode-' + [Guid]::NewGuid().ToString('N'))),
    [int]$MinimumTests = 1,
    [switch]$ConfirmProjectClosed
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Invoke-Unity.ps1')
$project = [IO.Path]::GetFullPath($ProjectPath)
$evidence = [IO.Path]::GetFullPath($EvidencePath)
New-Item -ItemType Directory -Path $evidence -Force | Out-Null
$xmlPath = Join-Path $evidence 'editmode.xml'
$logPath = Join-Path $evidence 'editmode.log'
if (Test-Path -LiteralPath $xmlPath) { throw "Refusing stale test results: $xmlPath" }
# Do not add -quit: the Test Framework owns completion and Editor exit.
Invoke-NightWatchUnity -Project $project -Arguments @('-runTests','-testPlatform','EditMode','-testResults',$xmlPath) -Log $logPath -ConfirmProjectClosed:$ConfirmProjectClosed
if (-not (Test-Path -LiteralPath $xmlPath)) { throw 'No NUnit XML produced.' }
[xml]$xml = Get-Content -LiteralPath $xmlPath -Raw
$run = $xml.'test-run'
if ($null -eq $run -or [int]$run.passed -lt $MinimumTests -or [int]$run.total -ne [int]$run.passed -or [int]$run.failed -ne 0 -or $run.result -ne 'Passed') {
    throw "EditMode baseline failed or incomplete; expected >=$MinimumTests tests. Inspect $xmlPath"
}
$baselineCases = @($xml.SelectNodes("//test-case[starts-with(@fullname, 'NightWatch.Tests.DeveloperA.UnitySetupTests.')]"))
if ($baselineCases.Count -lt 16 -or @($baselineCases | Where-Object { $_.result -ne 'Passed' }).Count) {
    throw "Expected all 16 Developer A setup cases to pass; other suites cannot substitute for this baseline. Inspect $xmlPath"
}
Write-Host "EditMode: $($run.passed)/$($run.total) passed, $($run.failed) failed. XML: $xmlPath"
[PSCustomObject]@{total=[int]$run.total; passed=[int]$run.passed; failed=[int]$run.failed; xml=$xmlPath; log=$logPath}
