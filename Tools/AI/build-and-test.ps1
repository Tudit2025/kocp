param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [switch]$CopyBack,
    [switch]$SkipBuild,
    [string]$TestFilter = 'Kocp.AI.Tests;Kocp.SceneReview.Tests.ParkMovementTests;Kocp.WeaponGameplay.Tests.GunplayTests;Kocp.WeaponGameplay.Tests.RagdollLifecycleTests'
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = Join-Path $taskRoot 'Temp/ParkAIValidation'
$taskLogs = Join-Path $taskRoot 'Logs/ParkAI'
$taskScene = 'Assets/Scenes/ParkPrototype03.unity'
$taskSceneHash = (Get-FileHash -LiteralPath "$taskRoot/$taskScene").Hash
New-Item -ItemType Directory -Force -Path $taskStage,$taskLogs | Out-Null
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage
function Invoke-Unity([string[]]$taskArguments, [string]$taskLogName) {
    $taskLogPath = Join-Path $taskLogs $taskLogName
    $taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-logFile',('"'+$taskLogPath+'"')) + $taskArguments
    $taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
    if ($taskProcess.ExitCode -ne 0) {
        Get-Content -LiteralPath $taskLogPath -Tail 65
        throw "Unity failed: $taskLogPath (exit $($taskProcess.ExitCode))"
    }
}
if (-not $SkipBuild) {
    Write-Output 'Building the AI encounter in an isolated copy of the current park scene.'
    Invoke-Unity @('-executeMethod','Kocp.SceneReview.Editor.ParkAiSceneBuilder.BuildBatch') 'Build.log'
    if (-not (Select-String -LiteralPath "$taskLogs/Build.log" -SimpleMatch 'PARK_AI_BUILD_OK' -Quiet)) { throw 'Build marker missing.' }
}
$taskResults = Join-Path $taskLogs 'Results.xml'
Write-Output 'Running perception, pathfinding, character lifecycle and weapon regression tests.'
Invoke-Unity @('-runTests','-testPlatform','EditMode','-testFilter',$TestFilter,'-testResults',('"'+$taskResults+'"')) 'Tests.log'
[xml]$taskReport = Get-Content -LiteralPath $taskResults -Raw -Encoding UTF8
if ($taskReport.'test-run'.result -ne 'Passed') { throw "Test assertions failed: $taskResults" }
if (Test-Path -LiteralPath "$taskStage/Logs/ParkAI/Encounter.png") {
    Copy-Item -LiteralPath "$taskStage/Logs/ParkAI/Encounter.png" -Destination "$taskLogs/Encounter.png"
}
if ($CopyBack) {
    if ((Get-FileHash -LiteralPath "$taskRoot/$taskScene").Hash -ne $taskSceneHash) { throw 'The park scene changed during validation. Re-run against the latest scene before publishing.' }
    $taskPublish = @('Assets/Game/ParkVisualReview/AI','Assets/Game/ParkPrototype03','Assets/Art/Characters/Appearance03/Meshes')
    foreach ($relative in @('Assets/Code/AI') + $taskPublish) {
        $source = Join-Path $taskStage $relative
        foreach ($file in Get-ChildItem -LiteralPath $source -Recurse -File -Filter '*.meta') {
            $destination = Join-Path $taskRoot $file.FullName.Substring($taskStage.Length + 1)
            if (Test-Path -LiteralPath $destination) {
                if ((Select-String -LiteralPath $destination -Pattern '^guid: ').Line -ne (Select-String -LiteralPath $file.FullName -Pattern '^guid: ').Line) { throw "GUID mismatch: $destination" }
            } else {
                New-Item -ItemType Directory -Force -Path (Split-Path $destination) | Out-Null
                Copy-Item -LiteralPath $file.FullName -Destination $destination
            }
        }
        if (-not (Test-Path -LiteralPath "$taskRoot/$relative.meta")) { Copy-Item -LiteralPath "$source.meta" -Destination "$taskRoot/$relative.meta" }
    }
    $taskEditorMeta = 'Assets/Editor/SceneReview/ParkAiSceneBuilder.cs.meta'
    if (-not (Test-Path -LiteralPath "$taskRoot/$taskEditorMeta")) { Copy-Item -LiteralPath "$taskStage/$taskEditorMeta" -Destination "$taskRoot/$taskEditorMeta" }
    foreach ($relative in $taskPublish) {
        & robocopy "$taskStage/$relative" "$taskRoot/$relative" /E /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "Could not publish $relative" }
    }
    Copy-Item -LiteralPath "$taskStage/$taskScene" -Destination "$taskRoot/$taskScene"
}
Write-Output "PASS: $($taskReport.'test-run'.passed) tests. Report: $taskResults; CopyBack=$CopyBack"
