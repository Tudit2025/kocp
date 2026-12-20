param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/FootstepsValidation',
    [switch]$CopyBack
)
$ErrorActionPreference = 'Stop'
$audioRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$audioStage = [IO.Path]::GetFullPath((Join-Path $audioRoot $Stage))
$audioLogs = Join-Path $audioRoot 'Logs/Footsteps'
New-Item -ItemType Directory -Force -Path $audioLogs | Out-Null
$originalHashes = @{}
Get-ChildItem -LiteralPath "$audioRoot/Assets/Audio/Footsteps" -Recurse -File | ForEach-Object { $originalHashes[$_.FullName] = (Get-FileHash -LiteralPath $_.FullName).Hash }
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $audioRoot -StageRoot $audioStage
function Show-AudioBuildErrors([string]$path) {
    Select-String -LiteralPath $path -Pattern 'error CS\d+|Exception:|error:|fatal|Could not establish|Failed to start' |
        Select-Object -Last 12 | ForEach-Object { Write-Output $_.Line }
}
$buildLog = Join-Path $audioLogs 'Build.log'
$arguments = @('-batchmode','-nographics','-job-worker-count','2','-gc-helper-count','2','-projectPath',('"'+$audioStage+'"'),'-executeMethod','Kocp.Audio.Editor.FootstepAudioBuilder.BuildBatch','-logFile',('"'+$buildLog+'"'))
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
if ($process.ExitCode -ne 0) { Show-AudioBuildErrors $buildLog; throw "Footstep build failed: $buildLog" }
$testLog = Join-Path $audioLogs 'Tests.log'
$results = Join-Path $audioLogs ('Tests-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.xml')
$filter = 'Kocp.Audio.Tests;Kocp.WeaponGameplay.Tests.WeaponAudioTests;Kocp.SceneReview.Tests.ParkMovementTests;Kocp.ProceduralAnimation.Tests.ProceduralAnimationTests'
$arguments = @('-batchmode','-nographics','-job-worker-count','2','-gc-helper-count','2','-projectPath',('"'+$audioStage+'"'),'-runTests','-testPlatform','EditMode','-testFilter',$filter,'-testResults',('"'+$results+'"'),'-logFile',('"'+$testLog+'"'))
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
if (-not (Test-Path -LiteralPath $results)) { Show-AudioBuildErrors $testLog; throw "No audio test report: $testLog" }
[xml]$report = Get-Content -LiteralPath $results -Raw -Encoding UTF8
if ($process.ExitCode -ne 0 -or $report.'test-run'.result -ne 'Passed') {
    $report.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object { Write-Output ($_.fullname + ': ' + $_.failure.message.InnerText) }
    throw "Footstep tests failed: $results"
}
if ($CopyBack) {
    $files = Get-ChildItem -LiteralPath "$audioStage/Assets/Audio/Footsteps" -Recurse -File
    foreach ($file in $files) {
        $target = Join-Path $audioRoot $file.FullName.Substring($audioStage.Length + 1)
        if (Test-Path -LiteralPath $target) {
            $expected = $originalHashes[$target]
            if (-not $expected) { $expected = (Get-FileHash -LiteralPath $file.FullName).Hash }
            if ((Get-FileHash -LiteralPath $target).Hash -ne $expected) { throw "Source changed during validation: $target" }
        }
    }
    foreach ($file in $files) {
        $target = Join-Path $audioRoot $file.FullName.Substring($audioStage.Length + 1)
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $target -Force
    }
}
Write-Output "PASS: $($report.'test-run'.passed) tests; report $results; CopyBack=$CopyBack"
