param([string]$ScratchRoot)
$ErrorActionPreference = 'Stop'
$spikeRepo = (Resolve-Path (Join-Path $PSScriptRoot '../../../..')).Path
if (-not $ScratchRoot) { $ScratchRoot = Join-Path $env:TEMP ('NightWatch-spike-check-' + [guid]::NewGuid().ToString('N')) }
$spikeScratch = [IO.Path]::GetFullPath($ScratchRoot)
if ($spikeScratch.StartsWith($spikeRepo + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or $spikeScratch -eq $spikeRepo) {
    throw 'ScratchRoot must be outside the Unity project.'
}
New-Item -ItemType Directory -Force (Join-Path $spikeScratch 'Pure'), (Join-Path $spikeScratch 'Tests') | Out-Null
$xmlRepo = [Security.SecurityElement]::Escape($spikeRepo.Replace('\', '/'))
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>netstandard2.1</TargetFramework><LangVersion>9.0</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup>
  <ItemGroup>
    <Compile Include="$xmlRepo/Assets/NightWatch/Contracts/*.cs" />
    <Compile Include="$xmlRepo/Assets/NightWatch/Fixtures/*.cs" />
    <Compile Include="$xmlRepo/Assets/NightWatch/Network/Roster/*.cs" />
    <Compile Include="$xmlRepo/Assets/NightWatch/Network/Replication/*.cs" />
  </ItemGroup>
</Project>
"@ | Set-Content (Join-Path $spikeScratch 'Pure/Pure.csproj')
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework><LangVersion>9.0</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup>
  <ItemGroup><ProjectReference Include="../Pure/Pure.csproj" /><PackageReference Include="NUnitLite" Version="3.13.3" />
    <Compile Include="$xmlRepo/Assets/NightWatch/Tests/EditMode/Contracts/ContractValueTests.cs" />
    <Compile Include="$xmlRepo/Assets/NightWatch/Tests/EditMode/Fixtures/CommandOrderingTests.cs" />
    <Compile Include="$xmlRepo/Assets/NightWatch/Tests/EditMode/Network/SteamSpikeTests.cs" />
    <Compile Include="Program.cs" />
  </ItemGroup>
</Project>
"@ | Set-Content (Join-Path $spikeScratch 'Tests/Tests.csproj')
'public static class Program { public static int Main(string[] args) => new NUnitLite.AutoRun().Execute(args); }' |
    Set-Content (Join-Path $spikeScratch 'Tests/Program.cs')
& dotnet build (Join-Path $spikeScratch 'Pure/Pure.csproj') --nologo
if ($LASTEXITCODE -ne 0) { throw 'Pure C# compile failed.' }
& dotnet run --project (Join-Path $spikeScratch 'Tests/Tests.csproj') -- --noheader "--result=$spikeScratch/scratch-tests.xml"
if ($LASTEXITCODE -ne 0) { throw 'Scratch tests failed.' }
[xml]$spikeResults = Get-Content -LiteralPath (Join-Path $spikeScratch 'scratch-tests.xml')
if ($spikeResults.'test-run'.result -ne 'Passed' -or [int]$spikeResults.'test-run'.total -ne 43 -or [int]$spikeResults.'test-run'.passed -ne 43 -or [int]$spikeResults.'test-run'.failed -ne 0 -or [int]$spikeResults.'test-run'.skipped -ne 0) {
    throw 'Missing cases or incomplete NUnit run.'
}
Write-Output "Scratch checks passed. Results: $spikeScratch/scratch-tests.xml. Unity and Steam remain UNVERIFIED."
