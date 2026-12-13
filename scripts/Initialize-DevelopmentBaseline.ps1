[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$SeedProject,
    [Parameter(Mandatory=$true)][string]$EvidenceRoot,
    [switch]$UseExistingResolvedPackages,
    [switch]$ConfirmProjectClosed
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Invoke-Unity.ps1')
$repo = Split-Path $PSScriptRoot -Parent
$seed = [IO.Path]::GetFullPath($SeedProject)
$evidence = [IO.Path]::GetFullPath($EvidenceRoot)
$runId = [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8)
$run = Join-Path $evidence ('nightwatch-setup-' + $runId)
# Unity's managed shader importers can fail at MAX_PATH even when the native
# Editor exits zero. Keep disposable checkout paths short, independently of logs.
$scratch = Join-Path (Split-Path $repo -Parent) ('nv-' + [Guid]::NewGuid().ToString('N').Substring(0,12))
$packageHost = Join-Path $scratch 'package-host'
$verification = Join-Path $scratch 'p'
New-Item -ItemType Directory -Path $run -Force | Out-Null
New-Item -ItemType Directory -Path $scratch -Force | Out-Null

function Invoke-CheckedGit {
    param([string]$At, [string[]]$GitArgs)
    $output = & git -C $At @GitArgs
    if ($LASTEXITCODE -ne 0) { throw "Git failed: $($GitArgs -join ' ')" }
    return $output
}
function Copy-GeneratedFiles {
    param([string]$From, [string]$To)
    New-Item -ItemType Directory -Path $To -Force | Out-Null
    foreach ($file in Get-ChildItem -LiteralPath $From -File) { Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $To $file.Name) -Force }
}
function Confirm-PackagePins {
    param([string]$At)
    $manifest = Get-Content -LiteralPath (Join-Path $At 'Packages\manifest.json') -Raw | ConvertFrom-Json
    $lock = Get-Content -LiteralPath (Join-Path $At 'Packages\packages-lock.json') -Raw | ConvertFrom-Json
    foreach ($pin in @(@('com.unity.render-pipelines.universal','17.3.0'),@('com.unity.inputsystem','1.20.1'),@('com.unity.test-framework','1.6.0'))) {
        if ($manifest.dependencies.($pin[0]) -ne $pin[1] -or $lock.dependencies.($pin[0]).version -ne $pin[1]) { throw "UPM did not resolve expected pin: $($pin[0])" }
    }
    if ((Get-Content -LiteralPath (Join-Path $At 'ProjectSettings\ProjectVersion.txt') -Raw) -notmatch 'm_EditorVersion: 6000\.3\.29f1') { throw 'Resolved project has wrong Editor pin.' }
}
function Confirm-TrackedClean {
    param([string]$At)
    # Unity emits LF even when core.autocrlf checked out CRLF. Compare repository-
    # normalized content, including the index separately so staged edits cannot
    # be hidden by an unstaged restoration of HEAD. Any Git error also fails.
    Invoke-CheckedGit -At $At -GitArgs @('diff','--cached','--quiet','HEAD','--') | Out-Null
    Invoke-CheckedGit -At $At -GitArgs @('diff','--quiet','HEAD','--') | Out-Null
}
function Confirm-SeedDestination {
    param([string]$At, [switch]$UseExistingResolvedPackages, [switch]$ConfirmProjectClosed)
    Confirm-NightWatchProjectClosed -Project $At -ConfirmProjectClosed:$ConfirmProjectClosed
    if ($UseExistingResolvedPackages) { return }
    foreach ($area in @('ProjectSettings','Packages')) {
        $folder = Join-Path $At $area
        if (Test-Path -LiteralPath $folder) {
            $existing = @(Get-ChildItem -LiteralPath $folder -Recurse -Force -File | Where-Object { $_.Name -ne '.gitkeep' })
            if ($existing.Count) {
                throw 'Destination already contains Unity settings or packages. Use -UseExistingResolvedPackages to resume; initial seeding never replaces existing files.'
            }
        }
    }
}

$branch = Invoke-CheckedGit -At $repo -GitArgs @('branch','--show-current')
if ($branch -ne 'setup/developer-a-unity-baseline') { throw "Wrong setup branch: $branch" }
Confirm-SeedDestination -At $repo -UseExistingResolvedPackages:$UseExistingResolvedPackages -ConfirmProjectClosed:$ConfirmProjectClosed
foreach ($required in @('ProjectSettings\ProjectVersion.txt','Packages\manifest.json','Packages\packages-lock.json')) {
    if (-not (Test-Path -LiteralPath (Join-Path $seed $required))) { throw "Missing Unity-generated seed file: $required" }
}
if ((Get-Content -LiteralPath (Join-Path $seed 'ProjectSettings\ProjectVersion.txt') -Raw) -notmatch 'm_EditorVersion: 6000\.3\.29f1') { throw 'Seed has wrong Editor pin.' }
$beforeHead = Invoke-CheckedGit -At $repo -GitArgs @('rev-parse','HEAD')
$protectedPaths = @('Assets/NightWatch/World','Assets/NightWatch/Presentation','Assets/NightWatch/Simulation','Assets/NightWatch/Content/Maps','Assets/NightWatch/Content/Tuning','Assets/NightWatch/Contracts','Assets/NightWatch/Fixtures')
$beforeProtected = @(Invoke-CheckedGit -At $repo -GitArgs (@('diff','--name-only',$beforeHead,'--') + $protectedPaths))
if ($beforeProtected.Count) { throw 'Protected B/C/shared files already have changes. Resolve ownership before running.' }
function Confirm-ProtectedWorkingFiles {
    $changed = @(Invoke-CheckedGit -At $repo -GitArgs (@('diff','--name-only',$beforeHead,'--') + $protectedPaths))
    if ($changed.Count) { throw "Unity operations changed protected B/C/shared tracked files: $($changed -join '; ')" }
}

$oldEvidence = $env:NWH_BASELINE_EVIDENCE_DIR
try {
    # Package installation happens in a fresh disposable project that has no URP-
    # dependent source yet, avoiding an initial compile-before-install deadlock.
    if ($UseExistingResolvedPackages) {
        Confirm-PackagePins -At $repo
        Write-Host 'Reuse verified UPM-generated package resolution; continue with configuration.'
    } else {
        Copy-GeneratedFiles -From (Join-Path $seed 'ProjectSettings') -To (Join-Path $packageHost 'ProjectSettings')
        Copy-GeneratedFiles -From (Join-Path $seed 'Packages') -To (Join-Path $packageHost 'Packages')
        $installerFolder = Join-Path $packageHost 'Assets\Editor'
        New-Item -ItemType Directory -Path $installerFolder -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Editor\PackageInstaller.cs') -Destination (Join-Path $installerFolder 'PackageInstaller.cs')
        Write-Host 'Resolve URP17.3.0, Input System1.20.1 and Test Framework1.6.0 through Unity Package Manager.'
        Invoke-NightWatchUnity -Project $packageHost -Arguments @('-executeMethod','NightWatch.PackageSetup.PackageInstaller.Install') -CompletionMarker '[NightWatchPackageSetup] Packages resolved successfully.' -Log (Join-Path $run '01-packages.log')
        Confirm-PackagePins -At $packageHost
        Confirm-SeedDestination -At $repo -ConfirmProjectClosed:$ConfirmProjectClosed
        Copy-GeneratedFiles -From (Join-Path $packageHost 'ProjectSettings') -To (Join-Path $repo 'ProjectSettings')
        Copy-GeneratedFiles -From (Join-Path $packageHost 'Packages') -To (Join-Path $repo 'Packages')
    }
    Invoke-NightWatchUnity -Project $repo -Arguments @('-quit','-executeMethod','NightWatch.Bootstrap.Editor.DevelopmentSetup.ConfigureAndVerifyRepeatability') -CompletionMarker '[NightWatchBaseline] Repeat configuration preserved asset GUIDs.' -Log (Join-Path $run '02-configure.log') -ConfirmProjectClosed:$ConfirmProjectClosed
    $workingTests = & (Join-Path $PSScriptRoot 'Test-EditMode.ps1') -ProjectPath $repo -EvidencePath (Join-Path $run 'working-tests') -MinimumTests 16 -ConfirmProjectClosed:$ConfirmProjectClosed
    & (Join-Path $PSScriptRoot 'Build-Windows.ps1') -ProjectPath $repo -OutputPath (Join-Path $run 'working-player\NightWatchHouse.exe') -LogPath (Join-Path $run '03-working-build.log') -ConfirmProjectClosed:$ConfirmProjectClosed
    Confirm-ProtectedWorkingFiles

    # This creates a LOCAL candidate commit only. It never pushes, merges or
    # publishes. Codex must review the candidate before opening the requested PR.
    $owned = @('ProjectSettings','Packages','Assets/NightWatch/Bootstrap','Assets/NightWatch/Tests/EditMode/DeveloperA','Assets/UniversalRenderPipelineGlobalSettings.asset','Assets/UniversalRenderPipelineGlobalSettings.asset.meta','Assets/DefaultVolumeProfile.asset','Assets/DefaultVolumeProfile.asset.meta','scripts','docs/architecture/UnityDevelopmentBaseline.md','README.md','.gitignore')
    $metadata = @('Assets/NightWatch.meta','Assets/NightWatch/Bootstrap.meta','Assets/NightWatch/Tests.meta','Assets/NightWatch/Tests/EditMode.meta','Assets/NightWatch/Tests/EditMode/DeveloperA.meta')
    foreach ($path in $metadata) { if (Test-Path -LiteralPath (Join-Path $repo $path)) { $owned += $path } }
    Invoke-CheckedGit -At $repo -GitArgs (@('add','--') + $owned) | Out-Null
    $staged = @(Invoke-CheckedGit -At $repo -GitArgs @('diff','--cached','--name-only'))
    foreach ($path in $staged) {
        if ($path -notmatch '^(ProjectSettings/|Packages/|Assets/NightWatch/Bootstrap/|Assets/NightWatch/Tests/EditMode/DeveloperA/|Assets/(UniversalRenderPipelineGlobalSettings|DefaultVolumeProfile)\.asset(\.meta)?$|scripts/|docs/architecture/UnityDevelopmentBaseline\.md$|README\.md$|\.gitignore$|Assets/NightWatch\.meta$|Assets/NightWatch/(Bootstrap|Tests)\.meta$|Assets/NightWatch/Tests/EditMode\.meta$|Assets/NightWatch/Tests/EditMode/DeveloperA\.meta$)') { throw "Unexpected staged path: $path" }
    }
    if ($staged.Count) { Invoke-CheckedGit -At $repo -GitArgs @('commit','-m','Add Unity development baseline for Developer C fixtures') | Out-Null }
    $sha = Invoke-CheckedGit -At $repo -GitArgs @('rev-parse','HEAD')
    $protectedChange = @(Invoke-CheckedGit -At $repo -GitArgs (@('diff','--name-only',$beforeHead,$sha,'--') + $protectedPaths))
    if ($protectedChange.Count) { throw 'Candidate changed protected B/C/shared files.' }
    Invoke-CheckedGit -At $repo -GitArgs @('clone','--no-hardlinks','--no-checkout',$repo,$verification) | Out-Null
    Invoke-CheckedGit -At $verification -GitArgs @('checkout','--detach',$sha) | Out-Null
    if (Test-Path -LiteralPath (Join-Path $verification 'Library')) { throw 'Fresh checkout unexpectedly contains Library cache.' }
    Invoke-NightWatchUnity -Project $verification -Arguments @('-quit') -Log (Join-Path $run '04-clean-import.log')
    $cleanTests = & (Join-Path $PSScriptRoot 'Test-EditMode.ps1') -ProjectPath $verification -EvidencePath (Join-Path $run 'clean-tests') -MinimumTests 16 -ConfirmProjectClosed
    $env:NWH_BASELINE_EVIDENCE_DIR = $run
    Invoke-NightWatchUnity -Project $verification -Arguments @('-quit','-executeMethod','NightWatch.Bootstrap.Editor.DevelopmentSetup.Report') -CompletionMarker '[NightWatchBaseline] Configuration report written.' -Log (Join-Path $run '05-clean-configuration.log') -ConfirmProjectClosed
    $player = Join-Path $run 'clean-player\NightWatchHouse.exe'
    & (Join-Path $PSScriptRoot 'Build-Windows.ps1') -ProjectPath $verification -OutputPath $player -LogPath (Join-Path $run '06-clean-build.log') -ConfirmProjectClosed
    Confirm-TrackedClean -At $verification

    $smokePath = Join-Path $run 'player-smoke.json'
    $playerLog = Join-Path $run 'player-smoke.log'
    $playerArgs = @('-batchmode','-force-d3d11','-screen-width','640','-screen-height','360','-logFile',('"'+$playerLog+'"'),'-baselineSmokeResult',('"'+$smokePath+'"'))
    $process = Start-Process -FilePath $player -ArgumentList $playerArgs -WindowStyle Hidden -PassThru
    if (-not $process.WaitForExit(90000)) { throw "Baseline player did not finish; process $($process.Id) was not killed. Inspect $playerLog" }
    $process.Refresh()
    if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $smokePath)) { throw 'Built player smoke did not complete.' }
    $smoke = Get-Content -LiteralPath $smokePath -Raw | ConvertFrom-Json
    if ($smoke.platform -ne 'WindowsPlayer' -or $smoke.editorVersion -ne '6000.3.29f1' -or
        $smoke.scene -ne 'Assets/NightWatch/Bootstrap/Scenes/Bootstrap.unity' -or
        $smoke.renderPipeline -notmatch 'UniversalRenderPipelineAsset' -or
        $smoke.graphicsDevice -ne 'Direct3D11' -or -not $smoke.inputSystem -or $smoke.legacyInput) { throw 'Built player configuration does not match baseline.' }
    Confirm-TrackedClean -At $verification
    Confirm-ProtectedWorkingFiles
    [ordered]@{
        complete=$true; commit=$sha; branch=$branch; repository='aayushkcodes/NightWatchHouse';
        editor='6000.3.29f1 (96d2fe17529c)'; cleanCheckout=$verification;
        tests=$cleanTests; workingTests=$workingTests; evidence=$run;
        shippingScene='Assets/NightWatch/Bootstrap/Scenes/Bootstrap.unity';
        status='Native checks completed. Local candidate only; independent review and PR publication remain pending.'
    } | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $run 'handoff.json') -Encoding UTF8
    Write-Host "Native baseline checks complete. Candidate: $sha"
    Write-Host "Return to Codex. Evidence: $run"
} catch {
    [ordered]@{complete=$false; stageError=$_.Exception.Message; evidence=$run; branch=$branch} |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $run 'failure.json') -Encoding UTF8
    throw
} finally { $env:NWH_BASELINE_EVIDENCE_DIR = $oldEvidence }
