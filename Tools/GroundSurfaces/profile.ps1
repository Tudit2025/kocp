param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/GroundSurfacesBake'
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
$taskTemp = [IO.Path]::GetFullPath((Join-Path $taskRoot 'Temp')) + [IO.Path]::DirectorySeparatorChar
if (-not $taskStage.StartsWith($taskTemp, [StringComparison]::OrdinalIgnoreCase)) { throw 'Profile stage must be under workspace Temp.' }
if (-not (Test-Path -LiteralPath "$taskStage/Assets/Game/ParkVisualReview/Meshes/Grass_LowMat.asset")) { throw 'Run build.ps1 first.' }
Copy-Item -LiteralPath "$taskRoot/Assets/Editor/SceneReview/ParkSurfacePerformance.cs","$taskRoot/Assets/Editor/SceneReview/ParkSurfacePerformance.cs.meta" -Destination "$taskStage/Assets/Editor/SceneReview" -Force
$taskLog = Join-Path $taskRoot 'Logs/GroundSurfaces/Performance.log'
$taskArgs = @('-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-executeMethod','Kocp.SceneReview.Editor.ParkSurfacePerformance.Start','-logFile',('"'+$taskLog+'"'))
$taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
if ($taskProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $taskLog -SimpleMatch 'GRASS_PROFILE_OK' -Quiet)) {
    Get-Content -LiteralPath $taskLog -Tail 30
    throw 'Grass profile failed.'
}
Copy-Item -Path "$taskStage/output/GroundSurfaces/GrassPerformance*" -Destination "$taskRoot/output/GroundSurfaces" -Force
Write-Output 'PASS: 0/500/2000 tufts, 60 warmup and 300 measured frames each; see output/GroundSurfaces/GrassPerformance.json.'
