$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
$testWorkspace = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../Temp/StageHelperTests/Source'))
$testStage = Join-Path $testWorkspace 'Temp/Validation'
New-Item -ItemType Directory -Force -Path "$testWorkspace/Assets/Code","$testWorkspace/Packages","$testWorkspace/ProjectSettings","$testStage/Assets/Code","$testWorkspace/Dependency" | Out-Null
[IO.File]::WriteAllText("$testWorkspace/Assets/Code/Current.cs", '// source stays unchanged')
[IO.File]::WriteAllText("$testStage/Assets/Code/Retired.cs", '// obsolete stage-only script')
[IO.File]::WriteAllText("$testWorkspace/Packages/manifest.json", '{"dependencies":{"local":"file:../Dependency"}}')
$testSourceHash = (Get-FileHash -LiteralPath "$testWorkspace/Assets/Code/Current.cs").Hash
Sync-UnityProjectStage -WorkspaceRoot $testWorkspace -StageRoot $testStage
if (Test-Path -LiteralPath "$testStage/Assets/Code/Retired.cs") { throw 'Retired scripts survived staging.' }
if ((Get-FileHash -LiteralPath "$testStage/Assets/Code/Current.cs").Hash -ne $testSourceHash) { throw 'Source copy mismatch.' }
if ((Get-FileHash -LiteralPath "$testWorkspace/Assets/Code/Current.cs").Hash -ne $testSourceHash) { throw 'Live source was modified.' }
$testManifest = Get-Content -LiteralPath "$testStage/Packages/manifest.json" -Raw | ConvertFrom-Json
if ($testManifest.dependencies.local -ne ('file:' + "$testWorkspace/Dependency".Replace('\','/'))) { throw 'Local package was not rebased.' }
foreach ($badDestination in @($testWorkspace, (Join-Path $testWorkspace 'Assets'), (Split-Path -Parent $testWorkspace))) {
    $rejected = $false
    try { Sync-UnityProjectStage -WorkspaceRoot $testWorkspace -StageRoot $badDestination }
    catch { $rejected = $true }
    if (-not $rejected) { throw "Unsafe destination accepted: $badDestination" }
}
$rejected = $false
try { Sync-UnityProjectStage -WorkspaceRoot $testWorkspace -StageRoot $testStage -RelativePaths @('../Outside') }
catch { $rejected = $true }
if (-not $rejected) { throw 'Escaping relative source accepted.' }
Write-Output 'PASS: stale scripts removed, source preserved, local packages rebased, unsafe paths rejected.'
