param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/SystemRefactorValidation',
    [switch]$CopyBack,
    [switch]$SkipBuild,
    [string]$TestFilter = 'Kocp.WorldMap.Tests;Kocp.Architecture.Tests;Kocp.CharacterMotion.Tests;Kocp.Combat.Tests'
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
$taskLogs = Join-Path $taskRoot 'Logs/WorldMap'
New-Item -ItemType Directory -Force -Path $taskLogs | Out-Null
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage
function Invoke-MapUnity([string[]]$taskExtra, [string]$taskLogName) {
    $taskLog = Join-Path $taskLogs $taskLogName
    $taskArguments = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-logFile',('"'+$taskLog+'"')) + $taskExtra
    $taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArguments -WindowStyle Hidden -PassThru -Wait
    if ($taskProcess.ExitCode -ne 0) { Get-Content -LiteralPath $taskLog -Tail 80; throw "Unity failed: $taskLog (exit $($taskProcess.ExitCode))" }
}
if (-not $SkipBuild) {
    Invoke-MapUnity @('-executeMethod','Kocp.WorldMap.Editor.MapDemoBuilder.BuildBatch') 'Build.log'
    if (-not (Select-String -LiteralPath "$taskLogs/Build.log" -SimpleMatch 'WORLD_MAP_BUILD_OK' -Quiet)) { throw 'Scene build marker missing.' }
}
$taskResult = Join-Path $taskLogs 'Results.xml'
if (Test-Path -LiteralPath $taskResult) { Remove-Item -LiteralPath $taskResult }
Invoke-MapUnity @('-runTests','-testPlatform','EditMode','-testFilter',$TestFilter,'-testResults',('"'+$taskResult+'"')) 'Tests.log'
[xml]$taskReport = Get-Content -LiteralPath $taskResult -Raw -Encoding UTF8
if ($taskReport.'test-run'.result -ne 'Passed') { throw "Failed assertions: $taskResult" }
if (Test-Path -LiteralPath "$taskStage/Logs/WorldMap/Scene.png") {
    Copy-Item -LiteralPath "$taskStage/Logs/WorldMap/Scene.png" -Destination "$taskLogs/Scene.png"
}
if ($CopyBack) {
    # Publish only this feature's assets/metadata, its scene, and the checked build scene list.
    foreach ($taskRelative in @('Assets/Code/WorldMap','Assets/Game/WorldMap')) {
        $taskSource = Join-Path $taskStage $taskRelative
        foreach ($taskFile in Get-ChildItem -LiteralPath $taskSource -Recurse -File) {
            if ($taskRelative -eq 'Assets/Code/WorldMap' -and $taskFile.Extension -ne '.meta') { continue }
            $taskDestination = Join-Path $taskRoot $taskFile.FullName.Substring($taskStage.Length + 1)
            if ($taskFile.Extension -eq '.meta' -and (Test-Path -LiteralPath $taskDestination)) {
                if ((Select-String -LiteralPath $taskDestination -Pattern '^guid: ').Line -ne (Select-String -LiteralPath $taskFile.FullName -Pattern '^guid: ').Line) { throw "GUID mismatch: $taskDestination" }
                continue
            }
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $taskDestination) | Out-Null
            Copy-Item -LiteralPath $taskFile.FullName -Destination $taskDestination
        }
        if (-not (Test-Path -LiteralPath "$taskRoot/$taskRelative.meta")) { Copy-Item -LiteralPath "$taskSource.meta" -Destination "$taskRoot/$taskRelative.meta" }
    }
    foreach ($taskRelative in @('Assets/Scenes/WorldMapDemo.unity','Assets/Scenes/WorldMapDemo.unity.meta','ProjectSettings/EditorBuildSettings.asset')) {
        Copy-Item -LiteralPath "$taskStage/$taskRelative" -Destination "$taskRoot/$taskRelative"
    }
}
Write-Output "PASS: $($taskReport.'test-run'.passed) tests. Report: $taskResult; CopyBack=$CopyBack"
