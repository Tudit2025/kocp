param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/ParkPrototype03',
    [string]$TestFilter = 'Kocp.AI.Tests.ParkAiTests;Kocp.AI.Tests.ParkPrototype03Tests;Kocp.SceneReview.Tests.ParkMovementTests;Kocp.Appearance.Tests',
    [switch]$CopyBack,
    [switch]$SkipTests,
    [switch]$CaptureRuntimePreview
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
$taskSourceHash = (Get-FileHash -LiteralPath "$taskRoot/Assets/Scenes/ParkPrototype03.unity").Hash
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage
New-Item -ItemType Directory -Force -Path "$taskRoot/Logs/ParkPrototype03" | Out-Null
function Invoke-ParkUnity([string[]]$taskExtra, [string]$taskLog, [switch]$Interactive) {
    $taskArgs = @('-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-logFile',('"'+$taskRoot+'/Logs/ParkPrototype03/'+$taskLog+'"')) + $taskExtra
    if (-not $Interactive) { $taskArgs = @('-batchmode') + $taskArgs }
    $taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
    if ($taskProcess.ExitCode -ne 0) { throw "Unity failed: Logs/ParkPrototype03/$taskLog" }
}
Invoke-ParkUnity @('-executeMethod','Kocp.SceneReview.Editor.ParkPrototype03Builder.BuildBatch') 'Build.log'
if (-not (Select-String -LiteralPath "$taskRoot/Logs/ParkPrototype03/Build.log" -SimpleMatch 'PARK_PROTOTYPE03_OK' -Quiet)) { throw 'Build marker missing.' }
if (-not $SkipTests) {
    $taskResults = "$taskRoot/Tools/ParkPrototype03/TestResults.xml"
    Invoke-ParkUnity @('-runTests','-testPlatform','EditMode','-testFilter',$TestFilter,'-testResults',('"'+$taskResults+'"')) 'Tests.log'
    [xml]$taskXml = Get-Content -LiteralPath $taskResults -Raw -Encoding UTF8
    if ($taskXml.'test-run'.result -ne 'Passed') { throw 'ParkPrototype03 tests failed.' }
}
if ($CaptureRuntimePreview) {
    Invoke-ParkUnity @('-executeMethod','Kocp.SceneReview.Editor.ParkPrototype03Capture.Start') 'Runtime.log' -Interactive
    if (-not (Select-String -LiteralPath "$taskRoot/Logs/ParkPrototype03/Runtime.log" -SimpleMatch 'PARK_PROTOTYPE03_RUNTIME_OK' -Quiet)) { throw 'Runtime capture failed.' }
}
if ($CopyBack) {
    if ((Get-FileHash -LiteralPath "$taskRoot/Assets/Scenes/ParkPrototype03.unity").Hash -ne $taskSourceHash) { throw 'Source park changed during build. Rebuild against its current version.' }
    $taskPublish = @('Assets/Game/ParkPrototype03','Assets/Art/Characters/Appearance03/Meshes','Assets/Scenes/ParkPrototype03.unity')
    foreach ($relative in $taskPublish) {
        $source = Join-Path $taskStage $relative; $target = Join-Path $taskRoot $relative
        $taskMetas = @("$source.meta")
        if (Test-Path -LiteralPath $source -PathType Container) { $taskMetas += @(Get-ChildItem -LiteralPath $source -Recurse -File -Filter '*.meta' | ForEach-Object FullName) }
        foreach ($meta in $taskMetas) {
            $destination = Join-Path $taskRoot $meta.Substring($taskStage.Length + 1)
            if ((Test-Path -LiteralPath $destination) -and (Select-String -LiteralPath $meta -Pattern '^guid: ').Line -ne (Select-String -LiteralPath $destination -Pattern '^guid: ').Line) { throw "GUID mismatch: $destination" }
        }
    }
    foreach ($relative in $taskPublish) {
        $source = Join-Path $taskStage $relative; $target = Join-Path $taskRoot $relative
        if (Test-Path -LiteralPath $source -PathType Container) {
            New-Item -ItemType Directory -Force -Path $target | Out-Null
            & robocopy $source $target /E /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
            if ($LASTEXITCODE -ge 8) { throw "Publish failed: $relative" }
        } else { Copy-Item -LiteralPath $source -Destination $target -Force }
        if (-not (Test-Path -LiteralPath "$target.meta")) { Copy-Item -LiteralPath "$source.meta" -Destination "$target.meta" }
    }
    foreach ($relative in @('Assets/Editor/SceneReview','Assets/Code/AI/ParkDemo','Assets/Code/AI/Tests/Editor')) {
        foreach ($file in Get-ChildItem -LiteralPath (Join-Path $taskStage $relative) -Recurse -File -Filter '*.meta') {
            $destination = Join-Path $taskRoot $file.FullName.Substring($taskStage.Length + 1)
            if (-not (Test-Path -LiteralPath $destination)) { Copy-Item -LiteralPath $file.FullName -Destination $destination }
        }
    }
    Copy-Item -LiteralPath "$PSScriptRoot/README.txt" -Destination "$taskRoot/Assets/Game/ParkPrototype03/README.txt" -Force
}
Write-Output "ParkPrototype03 validated. CopyBack=$CopyBack; TestsSkipped=$SkipTests"
