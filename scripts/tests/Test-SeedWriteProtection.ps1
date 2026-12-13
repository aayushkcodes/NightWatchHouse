$ErrorActionPreference='Stop'
$sourceRepo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$scratch=Join-Path $sourceRepo ('TestResults/seed-check-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
$seed=Join-Path $scratch 'seed'; $evidence=Join-Path $scratch 'evidence'
New-Item -ItemType Directory -Path (Join-Path $seed 'Packages'),(Join-Path $seed 'ProjectSettings') -Force | Out-Null
$versions=@{'com.unity.render-pipelines.universal'='17.3.0';'com.unity.inputsystem'='1.20.1';'com.unity.test-framework'='1.6.0'}
$script:manifest=@{dependencies=$versions}|ConvertTo-Json -Depth 4
$locked=@{};foreach($key in $versions.Keys){$locked[$key]=@{version=$versions[$key]}}
$script:packageLock=@{dependencies=$locked}|ConvertTo-Json -Depth 4
$global:NightWatchSeedGateFixture=@{launches=0;manifest=$script:manifest;packageLock=$script:packageLock}
[IO.File]::WriteAllText((Join-Path $seed 'Packages/manifest.json'),$script:manifest)
[IO.File]::WriteAllText((Join-Path $seed 'Packages/packages-lock.json'),$script:packageLock)
[IO.File]::WriteAllText((Join-Path $seed 'ProjectSettings/ProjectVersion.txt'),'m_EditorVersion: 6000.3.29f1')
function git {
    param([string]$C,[Parameter(ValueFromRemainingArguments=$true)][string[]]$GitArgs)
    $global:LASTEXITCODE=0
    switch($GitArgs[0]) {
        'branch' {'setup/developer-a-unity-baseline'}
        'rev-parse' {'0000000000000000000000000000000000000000'}
        'diff' {}
        default {throw ('Unexpected regression Git command: '+($GitArgs -join ' '))}
    }
}
function Start-Process {
    param($FilePath,$ArgumentList,$WindowStyle,[switch]$PassThru)
    $global:NightWatchSeedGateFixture.launches++
    $plain=@($ArgumentList|ForEach-Object{$_.Trim('"')})
    if($plain -notcontains 'NightWatch.PackageSetup.PackageInstaller.Install'){throw 'Simulated stop before Configure.'}
    $hostPath=$plain[[Array]::IndexOf($plain,'-projectPath')+1]
    New-Item -ItemType Directory -Path (Join-Path $hostPath 'Packages'),(Join-Path $hostPath 'ProjectSettings') -Force | Out-Null
    [IO.File]::WriteAllText((Join-Path $hostPath 'Packages/manifest.json'),$global:NightWatchSeedGateFixture.manifest)
    [IO.File]::WriteAllText((Join-Path $hostPath 'Packages/packages-lock.json'),$global:NightWatchSeedGateFixture.packageLock)
    [IO.File]::WriteAllText((Join-Path $hostPath 'ProjectSettings/ProjectVersion.txt'),'m_EditorVersion: 6000.3.29f1')
    [IO.File]::WriteAllText((Join-Path $hostPath 'ProjectSettings/ProjectSettings.asset'),'generated replacement')
    [IO.File]::WriteAllText($plain[[Array]::IndexOf($plain,'-logFile')+1],'[NightWatchPackageSetup] Packages resolved successfully.')
    $fake=[pscustomobject]@{Id=-1;ExitCode=0}
    $fake|Add-Member ScriptMethod WaitForExit {param($timeout)return $true}
    $fake|Add-Member ScriptMethod Refresh {}
    return $fake
}
$failed=0
foreach($held in @($false,$true)) {
    $label=if($held){'held destination marker'}else{'existing modified settings'}
    $repo=Join-Path $scratch $(if($held){'held'}else{'existing'})
    $scripts=Join-Path $repo 'scripts'
    New-Item -ItemType Directory -Path $scripts,(Join-Path $repo 'ProjectSettings'),(Join-Path $repo 'Packages') -Force|Out-Null
    foreach($file in @('Initialize-DevelopmentBaseline.ps1','Invoke-Unity.ps1')){Copy-Item -LiteralPath (Join-Path $sourceRepo ('scripts/'+$file)) -Destination (Join-Path $scripts $file)}
    New-Item -ItemType Directory -Path (Join-Path $scripts 'Editor')|Out-Null
    Copy-Item -LiteralPath (Join-Path $sourceRepo 'scripts/Editor/PackageInstaller.cs') -Destination (Join-Path $scripts 'Editor/PackageInstaller.cs')
    $sentinel=Join-Path $repo 'ProjectSettings/ProjectSettings.asset'
    [IO.File]::WriteAllText($sentinel,'uncommitted operator setting')
    $handle=$null
    if($held){$temp=Join-Path $repo 'Temp';New-Item -ItemType Directory -Path $temp|Out-Null;$handle=[IO.File]::Open((Join-Path $temp 'UnityLockfile'),[IO.FileMode]::Create,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)}
    $global:NightWatchSeedGateFixture.launches=0;$message=''
    try {& (Join-Path $scripts 'Initialize-DevelopmentBaseline.ps1') -SeedProject $seed -EvidenceRoot $evidence -ConfirmProjectClosed}catch{$message=$_.Exception.Message}
    finally {if($null -ne $handle){$handle.Dispose()}}
    $unchanged=[IO.File]::ReadAllText($sentinel) -eq 'uncommitted operator setting'
    $manifestAbsent=-not(Test-Path -LiteralPath (Join-Path $repo 'Packages/manifest.json'))
    $expectedGuard=if($held){$message -like 'Cannot confirm an inactive project lock*'}else{$message -like 'Destination already contains Unity settings or packages*'}
    if($unchanged -and $manifestAbsent -and $global:NightWatchSeedGateFixture.launches -eq 0 -and $expectedGuard){'PASS: '+$label+' rejected before destination writes or Editor launch'}
    else {$failed++;'FAIL: '+$label+'; unchanged='+$unchanged+'; manifestAbsent='+$manifestAbsent+'; launches='+$global:NightWatchSeedGateFixture.launches+'; error='+$message}
}
. (Join-Path $sourceRepo 'scripts/Invoke-Unity.ps1')
$tokens=$null;$errors=$null
$ast=[Management.Automation.Language.Parser]::ParseFile((Join-Path $sourceRepo 'scripts/Initialize-DevelopmentBaseline.ps1'),[ref]$tokens,[ref]$errors)
$node=$ast.Find({param($item)$item -is [Management.Automation.Language.FunctionDefinitionAst] -and $item.Name -eq 'Confirm-SeedDestination'},$true)
if($null -eq $node){throw 'Production seed-destination guard not found.'}
. ([scriptblock]::Create($node.Extent.Text))
$pristine=Join-Path $scratch 'pristine'
New-Item -ItemType Directory -Path (Join-Path $pristine 'ProjectSettings'),(Join-Path $pristine 'Packages') -Force|Out-Null
[IO.File]::WriteAllText((Join-Path $pristine 'ProjectSettings/.gitkeep'),'')
[IO.File]::WriteAllText((Join-Path $pristine 'Packages/.gitkeep'),'')
try {Confirm-SeedDestination -At $pristine;'PASS: pristine scaffold permits initial seeding'}catch{$failed++;'FAIL: pristine scaffold: '+$_.Exception.Message}
try {Confirm-SeedDestination -At (Join-Path $scratch 'existing') -UseExistingResolvedPackages;'PASS: existing settings permit explicit resume mode'}catch{$failed++;'FAIL: explicit resume: '+$_.Exception.Message}
try {Confirm-SeedDestination -At (Join-Path $scratch 'held') -UseExistingResolvedPackages -ConfirmProjectClosed;'PASS: confirmed free marker permits resume and remains intact'}catch{$failed++;'FAIL: confirmed free marker: '+$_.Exception.Message}
if(-not(Test-Path -LiteralPath (Join-Path $scratch 'held/Temp/UnityLockfile'))){throw 'The project marker was removed.'}
((5-$failed).ToString()+'/5 seed protection checks passed (mocked process/UPM, actual runner and file sharing).')
if($failed){throw 'Seed write protection regression failed.'}
