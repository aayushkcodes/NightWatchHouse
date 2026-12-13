[CmdletBinding()]
param(
    [string]$ProjectPath = (Split-Path $PSScriptRoot -Parent),
    [string]$OutputPath = (Join-Path (Split-Path $PSScriptRoot -Parent) 'Builds\Windows\NightWatchHouse.exe'),
    [string]$LogPath = (Join-Path (Split-Path $PSScriptRoot -Parent) ('Logs\build-' + [Guid]::NewGuid().ToString('N') + '.log')),
    [switch]$ConfirmProjectClosed
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Invoke-Unity.ps1')
$saved = $env:NWH_BASELINE_BUILD_PATH
try {
    $env:NWH_BASELINE_BUILD_PATH = [IO.Path]::GetFullPath($OutputPath)
    New-Item -ItemType Directory -Path (Split-Path ([IO.Path]::GetFullPath($LogPath)) -Parent) -Force | Out-Null
    Invoke-NightWatchUnity -Project ([IO.Path]::GetFullPath($ProjectPath)) -Arguments @('-quit','-executeMethod','NightWatch.Bootstrap.Editor.WindowsBuildEntry.BuildWindows') -CompletionMarker '[NightWatchBaseline] Windows build succeeded;' -Log ([IO.Path]::GetFullPath($LogPath)) -ConfirmProjectClosed:$ConfirmProjectClosed
    if (-not (Test-Path -LiteralPath $env:NWH_BASELINE_BUILD_PATH -PathType Leaf)) { throw 'Windows player output is missing.' }
} finally { $env:NWH_BASELINE_BUILD_PATH = $saved }
