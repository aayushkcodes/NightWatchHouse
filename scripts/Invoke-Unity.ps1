Set-StrictMode -Version Latest
function Confirm-NightWatchProjectClosed {
    param([string]$Project, [switch]$ConfirmProjectClosed)
    $lockPath = Join-Path $Project 'Temp\UnityLockfile'
    if (Test-Path -LiteralPath $lockPath) {
        if (-not $ConfirmProjectClosed) { throw "Unity left a project marker. Save and close this checkout, then rerun with -ConfirmProjectClosed: $Project" }
        $probe = $null
        try {
            $probe = [IO.File]::Open($lockPath, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::None)
        } catch { throw "Cannot confirm an inactive project lock. An Editor may still own it; save and close that checkout: $Project" }
        finally { if ($null -ne $probe) { $probe.Dispose() } }
        Write-Host 'Closed checkout confirmed; leaving the unused marker for Unity to handle.'
    }
}
function Invoke-NightWatchUnity {
    param([string]$Project, [string[]]$Arguments, [string]$Log, [string]$CompletionMarker = '', [switch]$ConfirmProjectClosed,
          [string]$Editor = 'C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe')
    if (-not (Test-Path -LiteralPath $Editor -PathType Leaf)) { throw "Missing pinned Editor: $Editor" }
    if (-not (Get-Item -LiteralPath $Editor).VersionInfo.ProductVersion.StartsWith('6000.3.29f1_')) { throw 'Wrong Editor patch.' }
    Confirm-NightWatchProjectClosed -Project $Project -ConfirmProjectClosed:$ConfirmProjectClosed
    if (Test-Path -LiteralPath $Log) { throw "Refusing to overwrite log: $Log" }
    $allArgs = @('-batchmode','-nographics','-projectPath',$Project,'-buildTarget','Win64','-logFile',$Log) + $Arguments
    $quoted = @($allArgs | ForEach-Object { '"' + $_ + '"' })
    Write-Host "Unity: $($Arguments -join ' ') - $Log"
    $process = Start-Process -FilePath $Editor -ArgumentList $quoted -WindowStyle Hidden -PassThru
    if (-not $process.WaitForExit(1800000)) { throw "Unity timed out; process $($process.Id) was not killed. Inspect $Log" }
    $process.Refresh()
    if (-not (Test-Path -LiteralPath $Log)) { throw "Unity produced no log: $Log" }
    $text = Get-Content -LiteralPath $Log -Raw
    if ($process.ExitCode -ne 0 -or [string]::IsNullOrWhiteSpace($text) -or $text -match 'error CS\d+|Compilation failed|Error resolving packages|Failed to resolve packages|Asset import failed|DirectoryNotFoundException|Host type is not matching any asset type|No valid Unity Editor license found|Could not establish a connection with the Unity Package Manager') {
        throw "Unity failed (exit $($process.ExitCode)); inspect $Log"
    }
    # EditorApplication.Exit(0) does not consistently emit Unity's generic
    # shutdown boilerplate. Require the process result and the stage's own proof.
    # Tests additionally require NUnit XML; import is followed by the test suite.
    if ($CompletionMarker -and -not $text.Contains($CompletionMarker)) {
        throw "Unity did not complete the requested stage; inspect $Log"
    }
}
