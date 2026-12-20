param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/WeaponParticlesValidation',
    [string]$TestFilter = 'Kocp.WeaponGameplay.Tests.WeaponParticleTests',
    [switch]$CopyBack
)
$ErrorActionPreference = 'Stop'
$particleRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$particleStage = [IO.Path]::GetFullPath((Join-Path $particleRoot $Stage))
$particleLogs = Join-Path $particleRoot 'Logs/WeaponParticles'
New-Item -ItemType Directory -Force -Path $particleLogs | Out-Null
$originalHashes = @{}
foreach ($relative in @('Assets/Game/WeaponParticles', 'Assets/Art/Weapons/Prefabs')) {
    $path = Join-Path $particleRoot $relative
    if (Test-Path -LiteralPath $path) {
        Get-ChildItem -LiteralPath $path -File -Recurse | ForEach-Object { $originalHashes[$_.FullName] = (Get-FileHash -LiteralPath $_.FullName).Hash }
    }
}
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $particleRoot -StageRoot $particleStage
$buildLog = Join-Path $particleLogs 'Build.log'
$buildArgs = @('-batchmode', '-force-d3d11', '-projectPath', ('"' + $particleStage + '"'),
    '-executeMethod', 'Kocp.Weapons.Editor.WeaponParticleBuilder.BuildBatch', '-logFile', ('"' + $buildLog + '"'))
$build = Start-Process -FilePath $Unity -ArgumentList $buildArgs -WindowStyle Hidden -PassThru -Wait
if ($build.ExitCode -ne 0) { Get-Content -LiteralPath $buildLog -Tail 60; throw 'Particle asset generation failed.' }
$testLog = Join-Path $particleLogs 'Tests.log'
# A unique result name prevents a stale report from making a failed launch look successful.
$results = Join-Path $particleLogs ('TestResults-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.xml')
$testArgs = @('-batchmode', '-force-d3d11', '-projectPath', ('"' + $particleStage + '"'), '-runTests',
    '-testPlatform', 'EditMode', '-testFilter', $TestFilter, '-testResults', ('"' + $results + '"'), '-logFile', ('"' + $testLog + '"'))
$test = Start-Process -FilePath $Unity -ArgumentList $testArgs -WindowStyle Hidden -PassThru -Wait
if (-not (Test-Path -LiteralPath $results)) { Get-Content -LiteralPath $testLog -Tail 60; throw 'Unity did not write particle test results.' }
[xml]$report = Get-Content -LiteralPath $results -Raw -Encoding UTF8
if ($test.ExitCode -ne 0 -or $report.'test-run'.result -ne 'Passed') {
    $report.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object { Write-Output ($_.fullname + ': ' + $_.failure.message.InnerText) }
    throw "Particle validation failed: $results"
}
if ($CopyBack) {
    $publishedFiles = @()
    foreach ($relative in @('Assets/Game/WeaponParticles', 'Assets/Art/Weapons/Prefabs')) {
        $source = Join-Path $particleStage $relative
        $publishedFiles += Get-ChildItem -LiteralPath $source -File -Recurse
    }
    $publishedFiles += Get-Item -LiteralPath (Join-Path $particleStage 'Assets/Game/WeaponParticles.meta')
    # Check every destination before any copy; don't overwrite edits made while Unity was validating.
    foreach ($file in $publishedFiles) {
        $destination = Join-Path $particleRoot $file.FullName.Substring($particleStage.Length + 1)
        if (Test-Path -LiteralPath $destination) {
            $hash = (Get-FileHash -LiteralPath $destination).Hash
            $expected = $originalHashes[$destination]
            if (-not $expected) { $expected = (Get-FileHash -LiteralPath $file.FullName).Hash }
            if ($hash -ne $expected) { throw "Source changed during validation; copy back stopped: $destination" }
        }
    }
    foreach ($file in $publishedFiles) {
        $destination = Join-Path $particleRoot $file.FullName.Substring($particleStage.Length + 1)
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
    }
}
Write-Output "PASS: $($report.'test-run'.passed) tests. Report: $results; copy back: $CopyBack"
