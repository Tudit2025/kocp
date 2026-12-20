param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [switch]$SkipBuild,
    [switch]$Release,
    [string]$Cases = '',
    [string]$Run = 'main'
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = Join-Path $taskRoot 'Temp/ParkGameplayPerformance'
$taskLogs = Join-Path $taskRoot 'Logs/Performance'
if ($Run -notmatch '^[a-zA-Z0-9_-]+$') { throw 'Run must be a simple directory name.' }
$taskOutput = Join-Path $taskRoot "output/Performance/$Run"
New-Item -ItemType Directory -Force -Path $taskLogs,$taskOutput | Out-Null
if (-not $SkipBuild) {
    . (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
    Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage
    & python (Join-Path $PSScriptRoot 'prepare_stage.py')
    if ($LASTEXITCODE -ne 0) { throw 'Probe preparation failed.' }
    $taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-executeMethod','ParkGameplayBuild.Run','-logFile',('"'+$taskLogs+'/Build.log"'))
    if($Release){$taskArgs += '-parkRelease'}
    $taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru
    $taskProcess.WaitForExit()
    if ($taskProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath "$taskLogs/Build.log" -SimpleMatch 'PARK_GAMEPLAY_BUILD_OK' -Quiet)) { throw "Build failed: $taskLogs/Build.log" }
}
$taskFolder = if($Release){'Build/GameplayPerformanceRelease'}else{'Build/GameplayPerformance'}
$taskPlayer = Join-Path $taskStage "$taskFolder/ParkPerformance.exe"
$taskArgs = @('-force-d3d11','-screen-fullscreen','0','-screen-width','1920','-screen-height','1080','-parkPerformance','-parkOutput',('"'+$taskOutput+'"'),'-logFile',('"'+$taskLogs+'/Player-'+$Run+'.log"'))
if ($Cases) { $taskArgs += '-parkCase', $Cases }
$taskProcess = Start-Process -FilePath $taskPlayer -ArgumentList $taskArgs -WindowStyle Hidden -PassThru
$taskProcess.WaitForExit()
if ($taskProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath "$taskLogs/Player-$Run.log" -SimpleMatch 'PARK_GAMEPLAY_PROFILE_OK' -Quiet)) { throw "Profile failed: $taskLogs/Player-$Run.log" }
Write-Output "PASS: standalone gameplay profile at $taskOutput"
