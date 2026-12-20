param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/GroundSurfacesBake',
    [switch]$CopyBack,
    [switch]$KeepBefore
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
$taskLogs = Join-Path $taskRoot 'Logs/GroundSurfaces'
New-Item -ItemType Directory -Force -Path $taskLogs | Out-Null
$taskHashes = @{}
foreach ($file in Get-ChildItem -LiteralPath "$taskRoot/Assets" -File -Recurse) {
    $taskHashes[$file.FullName.Substring($taskRoot.Length + 1).Replace('\','/')] = (Get-FileHash -LiteralPath $file.FullName).Hash
}
$taskHashes | ConvertTo-Json | Set-Content -LiteralPath "$taskLogs/SourceHashes.json" -Encoding UTF8
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage
function Invoke-GroundUnity([string[]]$Extra, [string]$Log) {
    $taskLog = Join-Path $taskLogs $Log
    $taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-logFile',('"'+$taskLog+'"')) + $Extra
    $taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
    if ($taskProcess.ExitCode -ne 0) { Get-Content -LiteralPath $taskLog -Tail 60; throw "Unity failed: $taskLog" }
}
Invoke-GroundUnity @('-executeMethod','Kocp.SceneReview.Editor.ParkReferenceSceneBuilder.GroundBatch',
    '-groundSourceRoot',('"'+$taskRoot+'/Tools/PixelMaterials/.cache"')) 'Build.log'
if (-not (Select-String -LiteralPath "$taskLogs/Build.log" -SimpleMatch 'GROUND_SURFACES_OK' -Quiet)) { throw 'Build marker missing.' }
# Test the exact merged scene that will be published, including untouched serialized fields.
$taskMergedScene = Join-Path $taskLogs 'MergedParkScene.unity'
& python (Join-Path $PSScriptRoot 'merge_scene.py') "$taskRoot/Assets/Scenes/ParkPrototype03.unity" "$taskStage/Assets/Scenes/ParkPrototype03.unity" $taskMergedScene
if ($LASTEXITCODE -ne 0) { throw 'Scene merge failed.' }
Copy-Item -LiteralPath $taskMergedScene -Destination "$taskStage/Assets/Scenes/ParkPrototype03.unity" -Force
$taskResults = Join-Path $taskLogs 'Results.xml'
if (Test-Path -LiteralPath $taskResults) { Remove-Item -LiteralPath $taskResults }
Invoke-GroundUnity @('-runTests','-testPlatform','EditMode','-testFilter','Kocp.GroundSurfaces.Tests;Kocp.WorldMap.Tests;Kocp.Vegetation.Tests;Kocp.SceneReview.Tests.ParkMovementTests',
    '-testResults',('"'+$taskResults+'"')) 'Tests.log'
[xml]$taskReport = Get-Content -LiteralPath $taskResults -Raw -Encoding UTF8
if ($taskReport.'test-run'.result -ne 'Passed') { throw "Tests failed: $taskResults" }
$taskOutput = Join-Path $taskRoot 'output/GroundSurfaces'
New-Item -ItemType Directory -Force -Path $taskOutput | Out-Null
Get-ChildItem -Path "$taskStage/output/GroundSurfaces/*.png" | Where-Object {
    -not ($KeepBefore -and $_.Name.EndsWith('_Before.png') -and (Test-Path -LiteralPath (Join-Path $taskOutput $_.Name)))
} | Copy-Item -Destination $taskOutput -Force
& python (Join-Path $PSScriptRoot 'review.py')
if ($LASTEXITCODE -ne 0) { throw 'Could not generate the ground review viewer.' }
if ($CopyBack) {
    $taskPublish = @('Assets/Scenes/ParkPrototype03.unity', 'Assets/Game/Vegetation/Materials/M_GrassDynamic.mat',
        'Assets/Game/ParkVisualReview/Settings/ParkGroundControl.png', 'Assets/Game/ParkVisualReview/Settings/ParkGroundControl.png.meta',
        'Assets/Art/GroundSurfaces.meta')
    foreach ($name in @('Grass_LowMat','Grass_ReedClump','Grass_SeedHeads')) {
        $taskPublish += "Assets/Game/ParkVisualReview/Meshes/$name.asset", "Assets/Game/ParkVisualReview/Meshes/$name.asset.meta"
    }
    $taskPublish += 'Assets/Game/ParkVisualReview/Dressing.meta'
    $taskPublish += Get-ChildItem -LiteralPath "$taskStage/Assets/Game/ParkVisualReview/Dressing" -Recurse -File |
        ForEach-Object { $_.FullName.Substring($taskStage.Length+1).Replace('\','/') }
    $taskPublish += Get-ChildItem -LiteralPath "$taskStage/Assets/Art/GroundSurfaces" -Recurse -File |
        ForEach-Object { $_.FullName.Substring($taskStage.Length+1).Replace('\','/') }
    foreach ($relative in $taskPublish) {
        $original = Join-Path $taskRoot $relative
        if ($taskHashes.ContainsKey($relative)) {
            if (-not (Test-Path -LiteralPath $original) -or (Get-FileHash -LiteralPath $original).Hash -ne $taskHashes[$relative]) {
                throw "Source changed during validation: $relative"
            }
        } elseif (Test-Path -LiteralPath $original) { throw "New destination appeared during validation: $relative" }
    }
    foreach ($relative in $taskPublish) {
        $destination = Join-Path $taskRoot $relative
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
        if ($relative -eq 'Assets/Scenes/ParkPrototype03.unity') {
            $taskMergedScene = Join-Path $taskLogs 'MergedParkScene.unity'
            & python (Join-Path $PSScriptRoot 'merge_scene.py') $destination (Join-Path $taskStage $relative) $taskMergedScene
            if ($LASTEXITCODE -ne 0) { throw 'Could not merge ground changes into the park scene.' }
            Copy-Item -LiteralPath $taskMergedScene -Destination $destination -Force
        } else {
            Copy-Item -LiteralPath (Join-Path $taskStage $relative) -Destination $destination -Force
        }
    }
}
Write-Output "PASS: $($taskReport.'test-run'.passed) tests; CopyBack=$CopyBack; captures=$taskOutput"
