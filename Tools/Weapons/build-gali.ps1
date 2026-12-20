param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/GalilARMBake',
    [switch]$CopyBack
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
$taskOutputs = @(
    'Assets/Art/Weapons/Meshes/SM_gali.asset',
    'Assets/Art/Weapons/Prefabs/W_gali.prefab',
    'Assets/Art/Weapons/Profiles/WP_gali.asset',
    'Assets/Art/Weapons/BuildReport.json',
    'Assets/Art/Weapons/AssetCatalog.csv',
    'Assets/Game/Weapons/Definitions/WD_gali.asset',
    'Assets/Game/Weapons/IntegrationReport.json',
    'Assets/Game/Weapons/IntegrationCatalog.csv',
    'Assets/Resources/CombatHud/Weapons/gali.png'
)
$taskHashes = @{}
foreach ($relative in $taskOutputs) {
    $path = Join-Path $taskRoot $relative
    if (-not (Test-Path -LiteralPath $path)) { throw "Expected existing production asset: $relative" }
    $taskHashes[$relative] = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
}
. (Join-Path $taskRoot 'Tools/Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage
$taskLogs = Join-Path $taskRoot 'Logs/GalilARM'
New-Item -ItemType Directory -Force -Path $taskLogs | Out-Null
$taskBuildLog = Join-Path $taskLogs 'Build.log'
$taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),
    '-executeMethod','Kocp.Weapons.Editor.GalilArmAssetBuilder.BuildBatch',
    '-weaponSourceRoot',('"'+$taskRoot+'/Tools/Weapons"'),'-logFile',('"'+$taskBuildLog+'"'))
$taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
if ($taskProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $taskBuildLog -SimpleMatch 'GALIL_ARM_OK' -Quiet)) { throw "Galil build failed: $taskBuildLog" }
$taskTestLog = Join-Path $taskLogs 'Tests.log'
$taskTestResult = Join-Path $taskLogs ('Tests-' + [Guid]::NewGuid().ToString('N') + '.xml')
$taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-runTests','-testPlatform','EditMode',
    '-testFilter','Kocp.WeaponGameplay.Tests', '-testResults',('"'+$taskTestResult+'"'),'-logFile',('"'+$taskTestLog+'"'))
$taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
if ($taskProcess.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $taskTestResult)) { throw "Galil tests failed: $taskTestLog" }
[xml]$taskTests = Get-Content -LiteralPath $taskTestResult -Raw
if ([int]$taskTests.'test-run'.failed -ne 0 -or [int]$taskTests.'test-run'.passed -lt 1) { throw "Tests did not pass: $taskTestResult" }
if ($CopyBack) {
    foreach ($relative in $taskOutputs) {
        if ((Get-FileHash -LiteralPath (Join-Path $taskRoot $relative) -Algorithm SHA256).Hash -ne $taskHashes[$relative]) { throw "Concurrent edit detected: $relative" }
        $staged = Join-Path $taskStage $relative
        if (-not (Test-Path -LiteralPath $staged)) { throw "Missing staged output: $relative" }
        $meta = Join-Path $taskRoot ($relative + '.meta')
        if ((Test-Path -LiteralPath $meta) -and (Get-FileHash -LiteralPath $meta).Hash -ne (Get-FileHash -LiteralPath ($staged + '.meta')).Hash) { throw "Asset metadata changed: $relative" }
    }
    foreach ($relative in $taskOutputs) { Copy-Item -LiteralPath (Join-Path $taskStage $relative) -Destination (Join-Path $taskRoot $relative) -Force }
    $taskBuilderMeta = 'Assets/Editor/Weapons/GalilArmAssetBuilder.cs.meta'
    if (-not (Test-Path -LiteralPath (Join-Path $taskRoot $taskBuilderMeta))) {
        Copy-Item -LiteralPath (Join-Path $taskStage $taskBuilderMeta) -Destination (Join-Path $taskRoot $taskBuilderMeta)
    }
}
Write-Output "GALIL_DELIVERY_OK passed=$($taskTests.'test-run'.passed) CopyBack=$CopyBack Stage=$taskStage Tests=$taskTestResult"
