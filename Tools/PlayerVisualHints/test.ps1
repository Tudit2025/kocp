param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$TestFilter = 'Kocp.PlayerVisualHints.Tests;Kocp.Throwables.Tests;Kocp.SceneReview.Tests.ParkMovementTests;Kocp.WeaponGameplay.Tests.PlayerVisualHintIntegrationTests;Kocp.WeaponGameplay.Tests.GunplayTests'
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = Join-Path $taskRoot 'Temp/PlayerVisualHintsTests'
$taskLogs = Join-Path $taskRoot 'Logs/PlayerVisualHints'
New-Item -ItemType Directory -Force -Path $taskStage,$taskLogs | Out-Null
Write-Output 'Staging the current project for isolated Unity validation.'
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage
$taskStamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$taskResults = Join-Path $taskLogs "Results-$taskStamp.xml"
$taskLog = Join-Path $taskLogs "Tests-$taskStamp.log"
$taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),
    '-runTests','-testPlatform','EditMode','-testFilter',$TestFilter,
    '-testResults',('"'+$taskResults+'"'),'-logFile',('"'+$taskLog+'"'))
Write-Output "Running Unity tests. Log: $taskLog"
$taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
if (-not (Test-Path -LiteralPath $taskResults)) {
    Get-Content -LiteralPath $taskLog -Tail 70
    throw "Unity produced no test report (exit $($taskProcess.ExitCode))."
}
[xml]$taskReport = Get-Content -LiteralPath $taskResults -Raw -Encoding UTF8
if ($taskProcess.ExitCode -ne 0 -or $taskReport.'test-run'.result -ne 'Passed') {
    $taskReport.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object {
        Write-Output ($_.fullname + ': ' + $_.failure.message.InnerText)
    }
    throw "Unity validation failed. See $taskResults and $taskLog"
}
Write-Output "PASS: $($taskReport.'test-run'.passed) tests. Report: $taskResults"
