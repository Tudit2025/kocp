param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$TestFilter = 'Kocp.',
    [string]$Stage = 'Temp/SystemRefactorValidation',
    [switch]$StageOnly
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
$taskLogs = Join-Path $taskRoot 'Logs/Architecture'
New-Item -ItemType Directory -Force -Path $taskLogs | Out-Null
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage -RelativePaths @(
    'Assets', 'Packages', 'ProjectSettings', 'Tools/MapPaths/catalog.json'
)
if ($StageOnly) { Write-Output "Staged: $taskStage"; exit 0 }
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$results = Join-Path $taskLogs "Results-$stamp.xml"
$log = Join-Path $taskLogs "Unity-$stamp.log"
$arguments = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-runTests',
    '-testPlatform','EditMode','-testFilter',$TestFilter,'-testResults',('"'+$results+'"'),'-logFile',('"'+$log+'"'))
Write-Output "Running $TestFilter; log: $log"
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru
$process.WaitForExit() # The shared licensing service may outlive this editor.
if (-not (Test-Path -LiteralPath $results)) { Get-Content -LiteralPath $log -Tail 50; throw "No test report (exit $($process.ExitCode))." }
[xml]$report = Get-Content -LiteralPath $results -Raw -Encoding UTF8
if ($process.ExitCode -ne 0 -or $report.'test-run'.result -ne 'Passed') {
    $report.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object { Write-Output ($_.fullname + ': ' + $_.failure.message.InnerText) }
    throw "Validation failed: $results"
}
Write-Output "PASS: $($report.'test-run'.passed) tests. Report: $results"
