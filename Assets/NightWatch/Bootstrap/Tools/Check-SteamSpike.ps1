param(
    [string]$ScratchRoot,
    [string]$BundledMonoEditorData,
    [string]$NUnitLiteDirectory
)
$ErrorActionPreference = 'Stop'
$spikeRepo = (Resolve-Path (Join-Path $PSScriptRoot '../../../..')).Path
if (-not $ScratchRoot) { $ScratchRoot = Join-Path $env:TEMP ('NightWatch-spike-check-' + [guid]::NewGuid().ToString('N')) }
$spikeScratch = [IO.Path]::GetFullPath($ScratchRoot)
if ($spikeScratch.StartsWith($spikeRepo + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or $spikeScratch -eq $spikeRepo) {
    throw 'ScratchRoot must be outside the Unity project.'
}
New-Item -ItemType Directory -Force (Join-Path $spikeScratch 'Pure'), (Join-Path $spikeScratch 'Tests') | Out-Null
$project = Join-Path $spikeRepo 'Assets/NightWatch'
$testRoot = Join-Path $project 'Tests/EditMode'
$resultFile = Join-Path $spikeScratch 'scratch-tests.xml'
$testMain = Join-Path $spikeScratch 'Tests/Program.cs'
'public static class Program { public static int Main(string[] args) => new NUnitLite.AutoRun().Execute(args); }' |
    Set-Content $testMain

if ($BundledMonoEditorData) {
    if (-not $NUnitLiteDirectory) { throw 'Supply a directory containing NUnitLite 3.13.3 and its NUnit framework DLL.' }
    $mono = Join-Path $BundledMonoEditorData 'MonoBleedingEdge/bin/mono.exe'
    $compiler = Join-Path $BundledMonoEditorData 'MonoBleedingEdge/lib/mono/4.5/csc.exe'
    $netstandard = Join-Path $BundledMonoEditorData 'NetStandard/ref/2.1.0/netstandard.dll'
    $nunit = Join-Path $NUnitLiteDirectory 'nunit.framework.dll'
    $nunitLite = Join-Path $NUnitLiteDirectory 'nunitlite.dll'
    $pure = Join-Path $spikeScratch 'Tests/Pure.dll'
    $testExe = Join-Path $spikeScratch 'Tests/Tests.exe'
    $pureSources = @(foreach ($folder in @('Contracts','Fixtures','Network/Roster','Network/Replication','Network/Voice')) {
        Get-ChildItem (Join-Path $project $folder) -Filter '*.cs' | ForEach-Object FullName
    })
    $testSources = @(foreach ($folder in @('Contracts','Fixtures','Network')) {
        Get-ChildItem (Join-Path $testRoot $folder) -Filter '*.cs' | ForEach-Object FullName
    })
    Copy-Item -LiteralPath $nunit, $nunitLite -Destination (Join-Path $spikeScratch 'Tests') -Force
    & $mono $compiler -nologo -noconfig -nostdlib+ -langversion:9 -warnaserror+ -target:library "-r:$netstandard" "-out:$pure" @pureSources
    if ($LASTEXITCODE -ne 0) { throw 'Pure C# compile failed.' }
    # NUnit targets .NET Standard 2.0. Production source compilation above suppresses no warnings.
    & $mono $compiler -nologo -noconfig -nostdlib+ -langversion:9 -warnaserror+ -nowarn:1701 -target:exe "-r:$netstandard" "-r:$pure" "-r:$nunit" "-r:$nunitLite" "-out:$testExe" $testMain @testSources
    if ($LASTEXITCODE -ne 0) { throw 'Scratch NUnit compile failed.' }
    & $mono $testExe --noheader "--work=$spikeScratch" "--result=$resultFile"
} else {
    $xmlRepo = [Security.SecurityElement]::Escape($spikeRepo.Replace('\', '/'))
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>netstandard2.1</TargetFramework><LangVersion>9.0</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup>
  <ItemGroup>
    <Compile Include="$xmlRepo/Assets/NightWatch/Contracts/*.cs" />
    <Compile Include="$xmlRepo/Assets/NightWatch/Fixtures/*.cs" />
    <Compile Include="$xmlRepo/Assets/NightWatch/Network/Roster/*.cs" />
    <Compile Include="$xmlRepo/Assets/NightWatch/Network/Replication/*.cs" />
    <Compile Include="$xmlRepo/Assets/NightWatch/Network/Voice/*.cs" />
  </ItemGroup>
</Project>
"@ | Set-Content (Join-Path $spikeScratch 'Pure/Pure.csproj')
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework><LangVersion>9.0</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup>
  <ItemGroup><ProjectReference Include="../Pure/Pure.csproj" /><PackageReference Include="NUnitLite" Version="3.13.3" />
    <Compile Include="$xmlRepo/Assets/NightWatch/Tests/EditMode/Contracts/ContractValueTests.cs" />
    <Compile Include="$xmlRepo/Assets/NightWatch/Tests/EditMode/Fixtures/CommandOrderingTests.cs" />
    <Compile Include="$xmlRepo/Assets/NightWatch/Tests/EditMode/Network/*.cs" />
    <Compile Include="Program.cs" />
  </ItemGroup>
</Project>
"@ | Set-Content (Join-Path $spikeScratch 'Tests/Tests.csproj')
    & dotnet build (Join-Path $spikeScratch 'Pure/Pure.csproj') --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Pure C# compile failed.' }
    & dotnet run --project (Join-Path $spikeScratch 'Tests/Tests.csproj') -- --noheader "--work=$spikeScratch" "--result=$resultFile"
}
if ($LASTEXITCODE -ne 0) { throw 'Scratch tests failed.' }
[xml]$spikeResults = Get-Content -LiteralPath $resultFile
$expectedTests = 98
if ($spikeResults.'test-run'.result -ne 'Passed' -or [int]$spikeResults.'test-run'.total -ne $expectedTests -or [int]$spikeResults.'test-run'.passed -ne $expectedTests -or [int]$spikeResults.'test-run'.failed -ne 0 -or [int]$spikeResults.'test-run'.skipped -ne 0) {
    throw 'Missing cases or incomplete NUnit run.'
}
Write-Output "Scratch checks passed. Results: $spikeScratch/scratch-tests.xml. Unity and Steam remain UNVERIFIED."
