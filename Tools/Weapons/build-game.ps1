param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/WeaponGameBake',
    [switch]$CopyBack,
    [switch]$SkipTests
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
if (-not $taskStage.StartsWith(($taskRoot + [IO.Path]::DirectorySeparatorChar), [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Staging must remain inside this workspace and cannot be the live project.'
}
New-Item -ItemType Directory -Force -Path $taskStage, "$taskStage/Assets/Art", "$taskStage/Assets/Editor", "$taskStage/Assets/Code", "$taskRoot/Logs" | Out-Null
foreach ($folder in @('Packages','ProjectSettings')) {
    Copy-Item -LiteralPath "$taskRoot/$folder" -Destination $taskStage -Recurse -Force
}
function Copy-AssetFolder([string]$relative) {
    $source = "$taskRoot/Assets/$relative"
    if (-not (Test-Path -LiteralPath $source)) { return }
    $parent = Split-Path -Parent "$taskStage/Assets/$relative"
    New-Item -ItemType Directory -Force -Path $parent | Out-Null
    Copy-Item -LiteralPath $source -Destination $parent -Recurse -Force
    if (Test-Path -LiteralPath "$source.meta") { Copy-Item -LiteralPath "$source.meta" -Destination "$taskStage/Assets/$relative.meta" -Force }
}
foreach ($folder in @('Audio','Art/PixelMaterials','Art/Weapons','Art/Characters','Art/MapProps','Editor/MapProps','Editor/PixelMaterials','Editor/Weapons','Code/ProceduralAnimation','Code/WeaponAssets','Code/WeaponGameplay','Code/Vegetation','Settings','ProceduralAnimation','Scenes','Game','InputSystem_Actions.inputactions')) {
    Copy-AssetFolder $folder
}
$taskLog = "$taskRoot/Logs/WeaponGameBuild.log"
$taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-executeMethod','Kocp.Weapons.Editor.WeaponGameBuilder.BuildBatch','-weaponSourceRoot',('"'+$taskRoot+'/Tools/Weapons"'),'-logFile',('"'+$taskLog+'"'))
$taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
if ($taskProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $taskLog -SimpleMatch 'WEAPON_GAME_BUILD_OK' -Quiet)) { throw "Game build failed: $taskLog" }
$review = Get-Content -LiteralPath "$taskStage/Assets/Game/Weapons/IntegrationReport.json" -Raw | ConvertFrom-Json
if ($review.status -ne 'PASS' -or $review.definitions -ne 12) { throw 'Weapon pose acceptance failed. Inspect IntegrationReport.json.' }
if (-not $SkipTests) {
    $testLog = "$taskRoot/Logs/WeaponGameTests.log"
    $testResult = "$taskRoot/Tools/Weapons/GameTestResults.xml"
    $testArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-runTests','-testPlatform','EditMode','-testResults',('"'+$testResult+'"'),'-logFile',('"'+$testLog+'"'))
    $testProcess = Start-Process -FilePath $Unity -ArgumentList $testArgs -WindowStyle Hidden -PassThru -Wait
    if ($testProcess.ExitCode -ne 0) { throw "Unity tests failed: $testLog" }
    [xml]$testXml = Get-Content -LiteralPath $testResult
    if ($testXml.'test-run'.result -ne 'Passed' -or [int]$testXml.'test-run'.failed -ne 0) { throw "Test assertions failed: $testResult" }
}
if ($CopyBack) {
    Copy-Item -LiteralPath "$taskStage/Assets/Audio" -Destination "$taskRoot/Assets" -Recurse -Force
    Copy-Item -LiteralPath "$taskStage/Assets/Audio.meta" -Destination "$taskRoot/Assets" -Force
    New-Item -ItemType Directory -Force -Path "$taskRoot/Assets/Game" | Out-Null
    Copy-Item -LiteralPath "$taskStage/Assets/Game/Weapons" -Destination "$taskRoot/Assets/Game" -Recurse -Force
    Copy-Item -LiteralPath "$taskStage/Assets/Game/Weapons.meta" -Destination "$taskRoot/Assets/Game" -Force
    if (-not (Test-Path -LiteralPath "$taskRoot/Assets/Game.meta")) { Copy-Item -LiteralPath "$taskStage/Assets/Game.meta" -Destination "$taskRoot/Assets" -Force }
    foreach ($file in @('WeaponsGameplay.unity','WeaponsGameplay.unity.meta')) {
        Copy-Item -LiteralPath "$taskStage/Assets/Scenes/$file" -Destination "$taskRoot/Assets/Scenes" -Force
    }
    foreach ($folder in @('Prefabs','Profiles')) {
        Copy-Item -LiteralPath "$taskStage/Assets/Art/Weapons/$folder" -Destination "$taskRoot/Assets/Art/Weapons" -Recurse -Force
    }
    Copy-Item -LiteralPath "$taskStage/ProjectSettings/EditorBuildSettings.asset" -Destination "$taskRoot/ProjectSettings/EditorBuildSettings.asset" -Force
    foreach ($folder in @('Code/WeaponGameplay','Code/WeaponAssets','Editor/Weapons')) {
        $base = "$taskStage/Assets/$folder"
        foreach ($meta in Get-ChildItem -LiteralPath $base -File -Filter '*.meta' -Recurse) {
            $relative = $meta.FullName.Substring($taskStage.Length + 1)
            $destination = Join-Path $taskRoot $relative
            # Existing GUIDs belong to the live workspace; only publish newly generated metadata.
            if (-not (Test-Path -LiteralPath $destination)) { Copy-Item -LiteralPath $meta.FullName -Destination $destination }
        }
        if (-not (Test-Path -LiteralPath "$taskRoot/Assets/$folder.meta")) { Copy-Item -LiteralPath "$base.meta" -Destination "$taskRoot/Assets/$folder.meta" }
    }
    if (-not $SkipTests) {
        & python "$taskRoot/Tools/Weapons/verify_game.py"
        if ($LASTEXITCODE -ne 0) { throw 'Published game references failed verification.' }
    }
}
Write-Output "Game weapons validated in $taskStage. CopyBack=$CopyBack; TestsSkipped=$SkipTests"
