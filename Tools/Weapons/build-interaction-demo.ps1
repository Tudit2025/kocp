param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/WeaponGameBake',
    [switch]$CopyBack,
    [switch]$SkipTests,
    [switch]$SkipRuntimePreview
)
$ErrorActionPreference='Stop'
$taskRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage=[IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
if(-not $taskStage.StartsWith(($taskRoot+[IO.Path]::DirectorySeparatorChar),[StringComparison]::OrdinalIgnoreCase)){throw 'Staging must be inside the workspace, separate from the live project.'}
New-Item -ItemType Directory -Force -Path $taskStage,"$taskStage/Assets","$taskRoot/Logs"|Out-Null
foreach($folder in @('Packages','ProjectSettings')){Copy-Item -LiteralPath "$taskRoot/$folder" -Destination $taskStage -Recurse -Force}
foreach($relative in @('Audio','Art/PixelMaterials','Art/Weapons','Art/Characters','Art/MapProps','Editor/MapProps','Editor/PixelMaterials','Editor/Weapons','Code/ProceduralAnimation','Code/WeaponAssets','Code/WeaponGameplay','Code/Vegetation','Settings','ProceduralAnimation','Scenes','Game','InputSystem_Actions.inputactions')){
    $source="$taskRoot/Assets/$relative";if(-not(Test-Path -LiteralPath $source)){continue}
    $parent=Split-Path -Parent "$taskStage/Assets/$relative";New-Item -ItemType Directory -Force -Path $parent|Out-Null
    Copy-Item -LiteralPath $source -Destination $parent -Recurse -Force
    if(Test-Path -LiteralPath "$source.meta"){Copy-Item -LiteralPath "$source.meta" -Destination "$taskStage/Assets/$relative.meta" -Force}
}
$taskLog="$taskRoot/Logs/WeaponInteractionDemoBuild.log"
$taskArgs=@('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-executeMethod','Kocp.Weapons.Editor.WeaponInteractionDemoBuilder.BuildBatch','-logFile',('"'+$taskLog+'"'))
$taskProcess=Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
if($taskProcess.ExitCode -ne 0 -or -not(Select-String -LiteralPath $taskLog -SimpleMatch 'WEAPON_INTERACTION_DEMO_OK' -Quiet)){throw "Demo build failed: $taskLog"}
if(-not $SkipTests){
    $testLog="$taskRoot/Logs/WeaponInteractionDemoTests.log";$testResult="$taskRoot/Tools/Weapons/InteractionDemoTestResults.xml"
    $testArgs=@('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-runTests','-testPlatform','EditMode','-testResults',('"'+$testResult+'"'),'-logFile',('"'+$testLog+'"'))
    $testProcess=Start-Process -FilePath $Unity -ArgumentList $testArgs -WindowStyle Hidden -PassThru -Wait
    if($testProcess.ExitCode -ne 0){throw "Demo tests failed: $testLog"}
    [xml]$result=Get-Content -LiteralPath $testResult
    if($result.'test-run'.result -ne 'Passed' -or [int]$result.'test-run'.failed -ne 0){throw 'Demo tests did not pass.'}
}
if(-not $SkipRuntimePreview){
    $previewLog="$taskRoot/Logs/GunplayRuntimePreview.log"
    $previewArgs=@('-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-executeMethod','Kocp.Weapons.Editor.GunplayReviewCapture.Start','-logFile',('"'+$previewLog+'"'))
    $previewProcess=Start-Process -FilePath $Unity -ArgumentList $previewArgs -WindowStyle Hidden -PassThru -Wait
    if($previewProcess.ExitCode -ne 0 -or -not(Select-String -LiteralPath $previewLog -SimpleMatch 'GUNPLAY_RUNTIME_PREVIEW_OK' -Quiet)){throw "Runtime preview failed: $previewLog"}
}
if($CopyBack){
    Copy-Item -LiteralPath "$taskStage/Assets/Audio" -Destination "$taskRoot/Assets" -Recurse -Force
    Copy-Item -LiteralPath "$taskStage/Assets/Audio.meta" -Destination "$taskRoot/Assets" -Force
    Copy-Item -LiteralPath "$taskStage/Assets/Game/WeaponInteractionDemo" -Destination "$taskRoot/Assets/Game" -Recurse -Force
    Copy-Item -LiteralPath "$taskStage/Assets/Game/WeaponInteractionDemo.meta" -Destination "$taskRoot/Assets/Game" -Force
    foreach($file in @('WeaponInteractionDemo.unity','WeaponInteractionDemo.unity.meta','WeaponsGameplay.unity','WeaponsGameplay.unity.meta')){Copy-Item -LiteralPath "$taskStage/Assets/Scenes/$file" -Destination "$taskRoot/Assets/Scenes" -Force}
    Copy-Item -LiteralPath "$taskStage/Assets/Game/Weapons/Definitions" -Destination "$taskRoot/Assets/Game/Weapons" -Recurse -Force
    Copy-Item -LiteralPath "$taskStage/Assets/Game/Weapons/IntegrationCatalog.csv" -Destination "$taskRoot/Assets/Game/Weapons/IntegrationCatalog.csv" -Force
    foreach($file in @('Player_Weapons.prefab','Player_Weapons.prefab.meta')){Copy-Item -LiteralPath "$taskStage/Assets/Game/Weapons/$file" -Destination "$taskRoot/Assets/Game/Weapons" -Force}
    Copy-Item -LiteralPath "$taskStage/ProjectSettings/EditorBuildSettings.asset" -Destination "$taskRoot/ProjectSettings/EditorBuildSettings.asset" -Force
    foreach($folder in @('Code/WeaponGameplay','Editor/Weapons')){
        foreach($meta in Get-ChildItem -LiteralPath "$taskStage/Assets/$folder" -File -Filter '*.meta' -Recurse){
            $destination=Join-Path $taskRoot $meta.FullName.Substring($taskStage.Length+1)
            if(-not(Test-Path -LiteralPath $destination)){Copy-Item -LiteralPath $meta.FullName -Destination $destination}
        }
    }
}
Write-Output "Weapon interaction scene built. CopyBack=$CopyBack; TestsSkipped=$SkipTests"
