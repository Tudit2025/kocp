param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/WorldMapIntegration',
    [string]$TestFilter = 'Kocp.',
    [switch]$CopyBack
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
$taskLogs = Join-Path $taskRoot 'Logs/WorldMapIntegration'
$taskPublishPaths = @('Assets/Scenes/ParkPrototype03.unity','Assets/Game/ParkVisualReview/AI/ParkAI_Navigation.asset',
    'Assets/Art/VisualThemes/Materials/M_FracturedBoundary.mat','Assets/Art/VisualThemes/Materials/M_FracturedBoundary.mat.meta')
$taskOriginalHashes = @{}
foreach ($taskRelative in $taskPublishPaths) {
    $taskPath = Join-Path $taskRoot $taskRelative
    $taskOriginalHashes[$taskRelative] = if (Test-Path -LiteralPath $taskPath) { (Get-FileHash -LiteralPath $taskPath).Hash } else { $null }
}
New-Item -ItemType Directory -Force -Path $taskLogs | Out-Null
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage
function Invoke-WorldMapUnity([string[]]$Extra, [string]$Log) {
    $taskLog = Join-Path $taskLogs $Log
    $taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-logFile',('"'+$taskLog+'"')) + $Extra
    $taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
    if ($taskProcess.ExitCode -ne 0) { Get-Content -LiteralPath $taskLog -Tail 60; throw "Unity failed: $taskLog" }
}
Invoke-WorldMapUnity @('-executeMethod','Kocp.SceneReview.Editor.ParkWorldMapBuilder.BuildBatch') 'Build.log'
if (-not (Select-String -LiteralPath "$taskLogs/Build.log" -SimpleMatch 'PARK_WORLD_MAP_OK' -Quiet)) { throw 'Build marker missing.' }
$taskResults = Join-Path $taskLogs 'Results.xml'
if (Test-Path -LiteralPath $taskResults) { Remove-Item -LiteralPath $taskResults }
Invoke-WorldMapUnity @('-runTests','-testPlatform','EditMode','-testFilter',$TestFilter,'-testResults',('"'+$taskResults+'"')) 'Tests.log'
[xml]$taskReport = Get-Content -LiteralPath $taskResults -Raw -Encoding UTF8
if ($taskReport.'test-run'.result -ne 'Passed') { throw "Tests failed: $taskResults" }
if (Test-Path -LiteralPath "$taskStage/Logs/WorldMapIntegration/ParkSeam.png") {
    Copy-Item -LiteralPath "$taskStage/Logs/WorldMapIntegration/ParkSeam.png" -Destination "$taskLogs/ParkSeam.png"
}
if ($CopyBack) {
    foreach ($taskRelative in $taskPublishPaths) {
        $taskPath = Join-Path $taskRoot $taskRelative
        $taskHash = if (Test-Path -LiteralPath $taskPath) { (Get-FileHash -LiteralPath $taskPath).Hash } else { $null }
        if ($taskHash -ne $taskOriginalHashes[$taskRelative]) {
            throw "Source changed during validation; preserving workspace asset: $taskRelative"
        }
    }
    foreach ($taskRelative in $taskPublishPaths) {
        Copy-Item -LiteralPath (Join-Path $taskStage $taskRelative) -Destination (Join-Path $taskRoot $taskRelative)
    }
}
Write-Output "PASS: $($taskReport.'test-run'.passed) tests. Report: $taskResults; CopyBack=$CopyBack"
