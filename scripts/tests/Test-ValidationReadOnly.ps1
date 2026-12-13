param([string]$Reference='')
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$sourcePath='Assets/NightWatch/Tests/EditMode/DeveloperA/Setup/UnitySetupTests.cs'
if($Reference){$source=(& git -C $repo show ($Reference+':'+$sourcePath)) -join "`n";if($LASTEXITCODE -ne 0){throw 'Cannot read regression reference source.'}}
else {$source=Get-Content -LiteralPath (Join-Path $repo $sourcePath) -Raw}
$match=[regex]::Match($source,'(?s)\[Test\] public void ExistingUrpAssetsKeepGuidsAndQualityBindings\(\).*?(?=        \[Test\])')
if(-not $match.Success){throw 'Production validation method was not found.'}
$sceneMatch=[regex]::Match($source,'(?s)\[Test\] public void ShippingListContainsOnlyBootstrap\(\).*?(?=        \[Test\])')
if(-not $sceneMatch.Success){throw 'Production scene validation method was not found.'}
$scratch=Join-Path $repo ('TestResults/readonly-check-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $scratch | Out-Null
$method='using System; using System.Linq; using NUnit.Framework; using UnityEditor; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal; using NightWatch.Bootstrap.Editor; namespace NightWatch.Tests.DeveloperA { public sealed class UnitySetupTests { '+$match.Value+$sceneMatch.Value+' } }'
$methodPath=Join-Path $scratch 'ValidationMethod.cs'
[IO.File]::WriteAllText($methodPath,$method)
$nunit=Get-ChildItem -LiteralPath (Join-Path $repo 'Library/PackageCache') -Recurse -Filter nunit.framework.dll -File | Select-Object -First 1
if($null -eq $nunit){throw 'Actual resolved NUnit dependency missing.'}
Copy-Item -LiteralPath $nunit.FullName -Destination (Join-Path $scratch 'nunit.framework.dll')
$exe=Join-Path $scratch 'ValidationReadOnlyChecks.exe'
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /target:exe ('/out:'+$exe) ('/reference:'+$nunit.FullName) (Join-Path $PSScriptRoot 'fixtures/ValidationReadOnlyChecks.cs') $methodPath
if($LASTEXITCODE -ne 0){throw 'Regression harness compilation failed.'}
& $exe
if($LASTEXITCODE -ne 0){throw 'Read-only validation regression failed.'}
