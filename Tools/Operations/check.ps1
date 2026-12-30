param()
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$stage=Join-Path $root 'Temp/OperationsChecks'
New-Item -ItemType Directory -Force -Path $stage | Out-Null
$project=@'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup>
  <ItemGroup><Compile Include="../../Assets/Code/Operations/Runtime/*.cs"/><Compile Include="../../Tools/Operations/RuntimeChecks.cs"/></ItemGroup>
</Project>
'@
[IO.File]::WriteAllText((Join-Path $stage 'Checks.csproj'),$project)
dotnet run --project (Join-Path $stage 'Checks.csproj') --verbosity quiet
if($LASTEXITCODE -ne 0){throw 'Operations checks failed.'}
