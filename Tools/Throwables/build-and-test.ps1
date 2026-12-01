param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/ThrowablesValidation',
    [string]$LogDirectory = 'Logs/Throwables',
    [switch]$CopyBack
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
if (-not $taskStage.StartsWith($taskRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Stage must be inside the workspace.'
}
$taskLogs = [IO.Path]::GetFullPath((Join-Path $taskRoot $LogDirectory))
if (-not $taskLogs.StartsWith($taskRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'LogDirectory must be inside the workspace.'
}
New-Item -ItemType Directory -Force -Path $taskStage,$taskLogs | Out-Null
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage
function Invoke-Unity([string[]]$taskArguments, [string]$taskLogName) {
    $taskLogPath = Join-Path $taskLogs $taskLogName
    $taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-logFile',('"'+$taskLogPath+'"')) + $taskArguments
    $taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
    if ($taskProcess.ExitCode -ne 0) {
        Get-Content -LiteralPath $taskLogPath -Tail 70
        throw "Unity failed: $taskLogPath"
    }
}
Write-Output 'Building isolated throwable sample.'
Invoke-Unity @('-executeMethod','Kocp.Throwables.Editor.ThrowableSampleBuilder.BuildBatch') 'Build.log'
if (-not (Select-String -LiteralPath "$taskLogs/Build.log" -SimpleMatch 'THROWABLE_SAMPLE_BUILD_OK' -Quiet)) { throw 'Build marker missing.' }
$taskResults = Join-Path $taskLogs 'Results.xml'
Invoke-Unity @('-runTests','-testPlatform','EditMode','-testFilter','Kocp.Throwables.Tests;Kocp.ProceduralAnimation.Tests.ThrowMotionTests;Kocp.PlayerVisualHints.Tests;Kocp.SceneReview.Tests.ParkMovementTests;Kocp.WeaponGameplay.Tests.PlayerVisualHintIntegrationTests;Kocp.WeaponGameplay.Tests.GunplayTests','-testResults',('"'+$taskResults+'"')) 'Tests.log'
[xml]$taskReport = Get-Content -LiteralPath $taskResults -Raw -Encoding UTF8
if ($taskReport.'test-run'.result -ne 'Passed') { throw "Test assertions failed: $taskResults" }
if ($CopyBack) {
    $taskAssets = 'Assets/Game/Throwables'
    New-Item -ItemType Directory -Force -Path "$taskRoot/$taskAssets" | Out-Null
    # The unified training scene also authors its dressed actors and range layout.
    $taskPublish = @($taskAssets,'Assets/Game/Appearance03','Assets/Art/Characters/Appearance03','Assets/Game/WeaponInteractionDemo')
    foreach ($relative in $taskPublish + @('Assets/Code/Throwables','Assets/Editor/Throwables')) {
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
    Copy-Item -LiteralPath "$taskStage/Assets/Scenes/CharacterDemo.unity" -Destination "$taskRoot/Assets/Scenes/CharacterDemo.unity" -Force
    foreach ($relative in $taskPublish) {
        & robocopy "$taskStage/$relative" "$taskRoot/$relative" /E /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "Could not publish $relative" }
    }
}
Write-Output "PASS: $($taskReport.'test-run'.passed) tests. Report: $taskResults; CopyBack=$CopyBack"
