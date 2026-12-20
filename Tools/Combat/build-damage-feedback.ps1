param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/DamageFeedbackValidation',
    [switch]$CopyBack
)
$ErrorActionPreference = 'Stop'
$feedbackRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$feedbackStage = [IO.Path]::GetFullPath((Join-Path $feedbackRoot $Stage))
$feedbackLogs = Join-Path $feedbackRoot 'Logs/DamageFeedback'
New-Item -ItemType Directory -Force -Path $feedbackLogs | Out-Null
$originalHashes = @{}
$assetRoot = Join-Path $feedbackRoot 'Assets/Game/DamageFeedback'
if (Test-Path -LiteralPath $assetRoot) {
    Get-ChildItem -LiteralPath $assetRoot -Recurse -File | ForEach-Object { $originalHashes[$_.FullName] = (Get-FileHash -LiteralPath $_.FullName).Hash }
}
if (Test-Path -LiteralPath "$assetRoot.meta") { $originalHashes["$assetRoot.meta"] = (Get-FileHash -LiteralPath "$assetRoot.meta").Hash }
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $feedbackRoot -StageRoot $feedbackStage
$buildLog = Join-Path $feedbackLogs 'Build.log'
$buildArgs = @('-batchmode','-nographics','-job-worker-count','2','-projectPath',('"'+$feedbackStage+'"'),
    '-executeMethod','Kocp.Audio.Editor.DamageFeedbackBuilder.BuildBatch','-logFile',('"'+$buildLog+'"'))
$build = Start-Process -FilePath $Unity -ArgumentList $buildArgs -WindowStyle Hidden -PassThru -Wait
if ($build.ExitCode -ne 0) { Get-Content -LiteralPath $buildLog -Tail 50; throw 'Damage feedback asset build failed.' }
$testLog = Join-Path $feedbackLogs 'Tests.log'
$results = Join-Path $feedbackLogs ('Tests-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.xml')
$testArgs = @('-batchmode','-nographics','-job-worker-count','2','-projectPath',('"'+$feedbackStage+'"'),
    '-runTests','-testPlatform','EditMode','-testFilter','Kocp.Combat.Tests;Kocp.Audio.Tests;Kocp.WorldMap.Tests.MapGameplayTests',
    '-testResults',('"'+$results+'"'),'-logFile',('"'+$testLog+'"'))
$test = Start-Process -FilePath $Unity -ArgumentList $testArgs -WindowStyle Hidden -PassThru -Wait
if (-not (Test-Path -LiteralPath $results)) { Get-Content -LiteralPath $testLog -Tail 50; throw 'Unity did not write damage feedback test results.' }
[xml]$report = Get-Content -LiteralPath $results -Raw -Encoding UTF8
if ($test.ExitCode -ne 0 -or $report.'test-run'.result -ne 'Passed') {
    $report.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object { Write-Output ($_.fullname + ': ' + $_.failure.message.InnerText) }
    throw "Damage feedback tests failed: $results"
}
if ($CopyBack) {
    $files = @(Get-ChildItem -LiteralPath "$feedbackStage/Assets/Game/DamageFeedback" -Recurse -File)
    $files += Get-Item -LiteralPath "$feedbackStage/Assets/Game/DamageFeedback.meta"
    foreach ($file in $files) {
        $destination = Join-Path $feedbackRoot $file.FullName.Substring($feedbackStage.Length + 1)
        if (Test-Path -LiteralPath $destination) {
            $expected = $originalHashes[$destination]
            if (-not $expected) { $expected = (Get-FileHash -LiteralPath $file.FullName).Hash }
            if ((Get-FileHash -LiteralPath $destination).Hash -ne $expected) { throw "Source changed during validation: $destination" }
        }
    }
    foreach ($file in $files) {
        $destination = Join-Path $feedbackRoot $file.FullName.Substring($feedbackStage.Length + 1)
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
    }
}
Write-Output "PASS: $($report.'test-run'.passed) tests; report $results; CopyBack=$CopyBack"
