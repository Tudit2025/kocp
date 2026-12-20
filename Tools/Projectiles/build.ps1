param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [switch]$CopyBack,
    [switch]$TestsOnly,
    [switch]$RefreshEffects,
    [switch]$VisualsOnly,
    [string]$TestFilter = 'Kocp.Projectiles.Tests;Kocp.Throwables.Tests;Kocp.WeaponGameplay.Tests.Slot23WeaponTests;Kocp.WorldMap.Tests;Kocp.Architecture.Tests'
)
$ErrorActionPreference = 'Stop'
$projectileRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$projectileStage = Join-Path $projectileRoot 'Temp/ProjectileValidation'
$projectileLogs = Join-Path $projectileRoot 'Logs/Projectiles'
New-Item -ItemType Directory -Force -Path $projectileLogs | Out-Null
$projectileOutputs = @('Assets/Game/Projectiles', 'Assets/Game/Projectiles.meta',
    'Assets/Game/Throwables/Prefabs/Grenade.prefab', 'Assets/Game/Weapons/Definitions',
    'Assets/Art/ThirdParty', 'Assets/Art/ThirdParty.meta',
    'Assets/Scenes/CharacterDemo.unity', 'Assets/Scenes/ParkPrototype03.unity', 'Assets/Scenes/WorldMapDemo.unity')
if ($VisualsOnly) { $projectileOutputs = @('Assets/Game/Projectiles', 'Assets/Game/Projectiles.meta', 'Assets/Art/ThirdParty', 'Assets/Art/ThirdParty.meta') }
$projectileHashes = @{}
foreach ($relative in $projectileOutputs) {
    $source = Join-Path $projectileRoot $relative
    if (Test-Path -LiteralPath $source) {
        Get-ChildItem -LiteralPath $source -File -Recurse | ForEach-Object { $projectileHashes[$_.FullName] = (Get-FileHash -LiteralPath $_.FullName).Hash }
    }
}
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
if ($VisualsOnly) {
    if (-not (Test-Path -LiteralPath "$projectileStage/Assets/Game/Projectiles/Resources/Projectiles/Catalog.asset")) { throw 'Run a full validation first.' }
    Sync-UnityProjectStage -WorkspaceRoot $projectileRoot -StageRoot $projectileStage -RelativePaths @('Assets/Editor/Projectiles','Assets/Art/ThirdParty') -SkipPackageResolution
} else { Sync-UnityProjectStage -WorkspaceRoot $projectileRoot -StageRoot $projectileStage }
if (-not $TestsOnly) {
    $buildLog = Join-Path $projectileLogs 'Build.log'
    $method = if ($RefreshEffects) { 'Kocp.Projectiles.Editor.ProjectileLibraryBuilder.RefreshEffectsBatch' } else { 'Kocp.Projectiles.Editor.ProjectileLibraryBuilder.BuildBatch' }
    $buildArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$projectileStage+'"'),'-executeMethod',
        $method,'-logFile',('"'+$buildLog+'"'))
    $build = Start-Process -FilePath $Unity -ArgumentList $buildArgs -WindowStyle Hidden -PassThru -Wait
    if ($build.ExitCode -ne 0) { Get-Content -LiteralPath $buildLog -Tail 70; throw 'Projectile generation failed.' }
}
$testLog = Join-Path $projectileLogs 'Tests.log'
$results = Join-Path $projectileLogs ('Results-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.xml')
$testArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$projectileStage+'"'),'-runTests','-testPlatform','EditMode',
    '-testFilter', $TestFilter, '-testResults',('"'+$results+'"'),'-logFile',('"'+$testLog+'"'))
$test = Start-Process -FilePath $Unity -ArgumentList $testArgs -WindowStyle Hidden -PassThru -Wait
if (-not (Test-Path -LiteralPath $results)) { Get-Content -LiteralPath $testLog -Tail 70; throw 'Unity did not write projectile test results.' }
[xml]$report = Get-Content -LiteralPath $results -Raw -Encoding UTF8
if ($test.ExitCode -ne 0 -or $report.'test-run'.result -ne 'Passed') {
    $report.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object { Write-Output ($_.fullname + ': ' + $_.failure.message.InnerText) }
    throw "Projectile validation failed: $results"
}
if ($CopyBack) {
    $files = foreach ($relative in $projectileOutputs) {
        $source = Join-Path $projectileStage $relative
        if (Test-Path -LiteralPath $source) { Get-ChildItem -LiteralPath $source -File -Recurse }
    }
    foreach ($file in $files) {
        $destination = Join-Path $projectileRoot $file.FullName.Substring($projectileStage.Length + 1)
        if ((Test-Path -LiteralPath $destination) -and (Get-FileHash -LiteralPath $destination).Hash -ne $projectileHashes[$destination])
        { throw "Destination changed during validation: $destination" }
    }
    foreach ($file in $files) {
        $destination = Join-Path $projectileRoot $file.FullName.Substring($projectileStage.Length + 1)
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
    }
}
Write-Output "PASS: $($report.'test-run'.passed) tests. $results; published=$CopyBack"
