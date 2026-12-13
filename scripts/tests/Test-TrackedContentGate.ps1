$ErrorActionPreference = 'Stop'
$runnerPath = Join-Path $PSScriptRoot '../Initialize-DevelopmentBaseline.ps1'
$parseTokens = $null; $parseErrors = $null
$ast = [Management.Automation.Language.Parser]::ParseFile($runnerPath, [ref]$parseTokens, [ref]$parseErrors)
if ($parseErrors.Count) { throw $parseErrors }
foreach ($name in @('Invoke-CheckedGit', 'Confirm-TrackedClean')) {
    $node = $ast.Find({ param($item) $item -is [Management.Automation.Language.FunctionDefinitionAst] -and $item.Name -eq $name }, $true)
    if ($null -eq $node) { throw "Missing production function: $name" }
    . ([scriptblock]::Create($node.Extent.Text))
}
$scratchRoot = Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'TestResults/GitGate'
New-Item -ItemType Directory -Path $scratchRoot -Force | Out-Null
$scratch = Join-Path $scratchRoot ('gt-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $scratch | Out-Null
function Invoke-RegressionGit { param([string[]]$GitArgs) Invoke-CheckedGit -At $scratch -GitArgs $GitArgs | Out-Null }
Invoke-RegressionGit @('init','--quiet')
Invoke-RegressionGit @('config','core.autocrlf','true')
Invoke-RegressionGit @('config','user.name','Gate Regression')
Invoke-RegressionGit @('config','user.email','gate-regression@example.invalid')
[IO.File]::WriteAllText((Join-Path $scratch '.gitattributes'), "* text=auto`r`n")
$tracked = Join-Path $scratch 'settings.asset'
[IO.File]::WriteAllText($tracked, "value: baseline`r`n")
Invoke-RegressionGit @('add','--','.gitattributes','settings.asset')
Invoke-RegressionGit @('commit','--quiet','-m','Regression baseline')
function Expect-Gate {
    param([string]$Name, [bool]$Accepted)
    $actual = $true
    try { Confirm-TrackedClean -At $scratch } catch { $actual = $false }
    if ($actual -ne $Accepted) { throw "Incorrect tracked-content gate: $Name" }
    Write-Output "PASS: $Name"
}
Expect-Gate 'initial tracked checkout' $true
[IO.File]::WriteAllText($tracked, "value: baseline`n")
Expect-Gate 'Unity LF rewrite of CRLF checkout' $true
[IO.File]::WriteAllText($tracked, "value: changed`n")
Expect-Gate 'unstaged setting edit' $false
Invoke-RegressionGit @('add','--','settings.asset')
Expect-Gate 'staged setting edit' $false
[IO.File]::WriteAllText($tracked, "value: baseline`n")
Expect-Gate 'staged edit canceled by unstaged restoration' $false
Invoke-RegressionGit @('restore','--staged','--','settings.asset')
Expect-Gate 'restored normalized baseline' $true
# Delete only the explicitly created file in this unique regression repository.
Remove-Item -LiteralPath $tracked
Expect-Gate 'tracked file deletion' $false
[IO.File]::WriteAllText($tracked, "value: baseline`n")
[IO.File]::WriteAllText((Join-Path $scratch 'generated.tmp'), 'untracked fixture')
Expect-Gate 'untracked cache file follows existing gate policy' $true
$failedAsExpected = $false
try { Confirm-TrackedClean -At (Join-Path $scratch 'not-a-repository') } catch { $failedAsExpected = $true }
if (-not $failedAsExpected) { throw 'Git invocation errors must fail verification.' }
'PASS: Git invocation error fails verification'
'9/9 tracked-content checks passed using real Git; no Unity was launched.'
