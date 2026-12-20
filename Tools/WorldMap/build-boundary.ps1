param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/WorldMapBoundary',
    [switch]$CopyBack
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
$taskLogs = Join-Path $taskRoot 'Logs/WorldMapBoundary'
$taskPaths = @('Assets/Scenes/ParkPrototype03.unity',
    'Assets/Art/VisualThemes/Materials/M_FracturedBoundary.mat',
    'Assets/Art/VisualThemes/Materials/M_FracturedBoundary.mat.meta')
$taskHashes = @{}
foreach ($relative in $taskPaths) {
    $path = Join-Path $taskRoot $relative
    $taskHashes[$relative] = if (Test-Path -LiteralPath $path) { (Get-FileHash -LiteralPath $path).Hash } else { $null }
}
New-Item -ItemType Directory -Force -Path $taskLogs | Out-Null
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage
function Invoke-BoundaryUnity([string[]]$Extra, [string]$Log) {
    $taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-logFile',('"'+(Join-Path $taskLogs $Log)+'"')) + $Extra
    $taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
    if ($taskProcess.ExitCode -ne 0) { Get-Content -LiteralPath (Join-Path $taskLogs $Log) -Tail 70; throw "Unity failed: $Log" }
}
Invoke-BoundaryUnity @('-executeMethod','Kocp.SceneReview.Editor.ParkBoundaryBuilder.BuildBatch') 'Build.log'
if (-not (Select-String -LiteralPath "$taskLogs/Build.log" -SimpleMatch 'PARK_BOUNDARY_OK' -Quiet)) { throw 'Build marker missing.' }
$taskResults = Join-Path $taskLogs 'Results.xml'
if (Test-Path -LiteralPath $taskResults) { Remove-Item -LiteralPath $taskResults }
Invoke-BoundaryUnity @('-runTests','-testPlatform','EditMode','-testFilter','Kocp.WorldMap.Tests','-testResults',('"'+$taskResults+'"')) 'Tests.log'
[xml]$taskReport = Get-Content -LiteralPath $taskResults -Raw -Encoding UTF8
if ($taskReport.'test-run'.result -ne 'Passed') { throw "Tests failed: $taskResults" }
if ($CopyBack) {
    foreach ($relative in $taskPaths) {
        $path = Join-Path $taskRoot $relative
        $hash = if (Test-Path -LiteralPath $path) { (Get-FileHash -LiteralPath $path).Hash } else { $null }
        if ($hash -ne $taskHashes[$relative]) { throw "Source changed during validation: $relative" }
    }
    foreach ($relative in $taskPaths) { Copy-Item -LiteralPath (Join-Path $taskStage $relative) -Destination (Join-Path $taskRoot $relative) }
}
Write-Output "PASS: $($taskReport.'test-run'.passed) tests; CopyBack=$CopyBack"
