param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [switch]$CopyBack,
    [switch]$TestsOnly,
    [string]$TestFilter = 'Kocp.Consumables.Tests;Kocp.Health.Tests;Kocp.Throwables.Tests;Kocp.ProceduralAnimation.Tests;Kocp.WeaponGameplay.Tests.WeaponPointerTests;Kocp.Architecture.Tests'
)
$ErrorActionPreference = 'Stop'
$consumableRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$consumableStage = Join-Path $consumableRoot 'Temp/ConsumableValidation'
$consumableLogs = Join-Path $consumableRoot 'Logs/Consumables'
New-Item -ItemType Directory -Force -Path $consumableLogs | Out-Null
$consumableOutputs = @('Assets/Game/Consumables', 'Assets/Game/Consumables.meta',
    'Assets/Audio/Consumables', 'Assets/Audio/Consumables.meta',
    'Assets/Scenes/CharacterDemo.unity', 'Assets/Scenes/ParkPrototype03.unity')
$consumableHashes = @{}
foreach ($relative in $consumableOutputs) {
    $source = Join-Path $consumableRoot $relative
    if (Test-Path -LiteralPath $source) {
        Get-ChildItem -LiteralPath $source -File -Recurse | ForEach-Object { $consumableHashes[$_.FullName] = (Get-FileHash -LiteralPath $_.FullName).Hash }
    }
}
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $consumableRoot -StageRoot $consumableStage
if (-not $TestsOnly) {
    $buildLog = Join-Path $consumableLogs 'Build.log'
    $argsBuild = @('-batchmode','-force-d3d11','-projectPath',('"'+$consumableStage+'"'),'-executeMethod',
        'Kocp.Consumables.Editor.ConsumableLibraryBuilder.BuildBatch','-logFile',('"'+$buildLog+'"'))
    $build = Start-Process -FilePath $Unity -ArgumentList $argsBuild -WindowStyle Hidden -PassThru -Wait
    if ($build.ExitCode -ne 0) { Get-Content -LiteralPath $buildLog -Tail 70; throw 'Consumable build failed.' }
}
$testLog = Join-Path $consumableLogs 'Tests.log'
$results = Join-Path $consumableLogs ('Results-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.xml')
$argsTest = @('-batchmode','-force-d3d11','-projectPath',('"'+$consumableStage+'"'),'-runTests','-testPlatform','EditMode',
    '-testFilter',$TestFilter,'-testResults',('"'+$results+'"'),'-logFile',('"'+$testLog+'"'))
$tests = Start-Process -FilePath $Unity -ArgumentList $argsTest -WindowStyle Hidden -PassThru -Wait
if (-not (Test-Path -LiteralPath $results)) { Get-Content -LiteralPath $testLog -Tail 70; throw 'Missing test report.' }
[xml]$report = Get-Content -LiteralPath $results -Raw -Encoding UTF8
if ($tests.ExitCode -ne 0 -or $report.'test-run'.result -ne 'Passed') {
    $report.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object { Write-Output ($_.fullname + ': ' + $_.failure.message.InnerText) }
    throw "Consumable tests failed: $results"
}
if ($CopyBack) {
    $files = foreach ($relative in $consumableOutputs) {
        $source = Join-Path $consumableStage $relative
        if (Test-Path -LiteralPath $source) { Get-ChildItem -LiteralPath $source -File -Recurse }
    }
    foreach ($file in $files) {
        $destination = Join-Path $consumableRoot $file.FullName.Substring($consumableStage.Length + 1)
        if ((Test-Path -LiteralPath $destination) -and (Get-FileHash -LiteralPath $destination).Hash -ne $consumableHashes[$destination])
        { throw "Source changed during validation: $destination" }
    }
    foreach ($file in $files) {
        $destination = Join-Path $consumableRoot $file.FullName.Substring($consumableStage.Length + 1)
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
    }
}
Write-Output "PASS: $($report.'test-run'.passed) tests; copied=$CopyBack; $results"
