param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/AppearanceBake',
    [switch]$CopyBack,
    [switch]$SkipTests,
    [switch]$RebuildWeapons,
    [switch]$CaptureRuntimePreview
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
if (-not $taskStage.StartsWith($taskRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Stage must be inside the workspace.' }
New-Item -ItemType Directory -Force -Path $taskStage,"$taskRoot/Logs" | Out-Null
foreach ($folder in @('Assets','Packages','ProjectSettings')) {
    & robocopy "$taskRoot/$folder" "$taskStage/$folder" /E /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Could not stage $folder." }
}
New-Item -ItemType Directory -Force -Path "$taskStage/Tools/PixelMaterials" | Out-Null
Copy-Item -LiteralPath "$taskRoot/Tools/PixelMaterials/materials.json" -Destination "$taskStage/Tools/PixelMaterials/materials.json" -Force
# Local file dependencies are relative to Packages/manifest.json. The isolated
# project must refer to the same package, not a different path under Temp.
$taskManifestPath = Join-Path $taskStage 'Packages/manifest.json'
$taskManifest = Get-Content -LiteralPath $taskManifestPath -Raw | ConvertFrom-Json
foreach ($dependency in $taskManifest.dependencies.PSObject.Properties) {
    $value = [string]$dependency.Value
    if (-not $value.StartsWith('file:')) { continue }
    $localPath = $value.Substring(5)
    if ([IO.Path]::IsPathRooted($localPath)) { continue }
    $resolved = [IO.Path]::GetFullPath((Join-Path "$taskRoot/Packages" $localPath))
    if (-not (Test-Path -LiteralPath $resolved)) { throw "Local package dependency is missing: $($dependency.Name)" }
    $dependency.Value = 'file:' + $resolved.Replace('\','/')
}
[IO.File]::WriteAllText($taskManifestPath, ($taskManifest | ConvertTo-Json -Depth 50) + [Environment]::NewLine)
$taskLog = "$taskRoot/Logs/AppearanceBuild.log"
$taskMethod = if ($RebuildWeapons) { 'Kocp.Weapons.Editor.WeaponGameBuilder.BuildBatch' } else { 'Kocp.Appearance.Editor.AppearanceBuilder.BuildBatch' }
$taskMarker = if ($RebuildWeapons) { 'WEAPON_INTERACTION_DEMO_OK' } else { 'APPEARANCE_BUILD_OK' }
$taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-executeMethod',$taskMethod,'-weaponSourceRoot',('"'+$taskRoot+'/Tools/Weapons"'),'-logFile',('"'+$taskLog+'"'))
$taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
if ($taskProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $taskLog -SimpleMatch $taskMarker -Quiet)) { throw "Appearance build failed: $taskLog" }
if (-not $SkipTests) {
    $taskResults = "$taskRoot/Tools/Appearance/TestResults.xml"
    $taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-runTests','-testPlatform','EditMode','-assemblyNames','Kocp.Appearance.Tests;Kocp.WeaponGameplay.Tests','-testResults',('"'+$taskResults+'"'),'-logFile',('"'+$taskRoot+'/Logs/AppearanceTests.log"'))
    $taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
    if ($taskProcess.ExitCode -ne 0) { throw 'Appearance tests failed.' }
    [xml]$taskXml = Get-Content -LiteralPath $taskResults
    if ($taskXml.'test-run'.result -ne 'Passed') { throw 'Appearance test assertions failed.' }
}
if ($CaptureRuntimePreview) {
    $taskPreviewLog = "$taskRoot/Logs/GunplayRuntimePreview.log"
    $taskPreviewArgs = @('-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-executeMethod','Kocp.Weapons.Editor.GunplayReviewCapture.Start','-logFile',('"'+$taskPreviewLog+'"'))
    $taskPreviewProcess = Start-Process -FilePath $Unity -ArgumentList $taskPreviewArgs -WindowStyle Hidden -PassThru -Wait
    if ($taskPreviewProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $taskPreviewLog -SimpleMatch 'GUNPLAY_RUNTIME_PREVIEW_OK' -Quiet)) { throw "Runtime preview failed: $taskPreviewLog" }
}
if ($CopyBack) {
    $taskPublish = @('Assets/Art/Characters/Appearance','Assets/Game/Appearance','Assets/Game/WeaponInteractionDemo',
        'Assets/Scenes/CharacterDemo.unity','Assets/Scenes/AppearanceWardrobe.unity','Assets/Scenes/WeaponsGameplay.unity','Assets/Scenes/WeaponInteractionDemo.unity',
        'Assets/ProceduralAnimation/TacticalAnimation_Demo.unity','Assets/Art/PixelMaterials/Shaders','Assets/Art/PixelMaterials/Effects',
        'Assets/Art/PixelMaterials/Materials/Character/M_Skin_Light.mat','Assets/Art/PixelMaterials/Materials/Character/M_Skin_Medium.mat','Assets/Art/PixelMaterials/Materials/Character/M_Skin_Dark.mat',
        'Assets/Settings/PC_Renderer.asset','Assets/Settings/Mobile_Renderer.asset','Assets/Art/PixelMaterials/BuildReport.json')
    if (Test-Path -LiteralPath "$taskStage/Assets/Game/Vegetation/Preview/DynamicGrassDemo.unity") { $taskPublish += 'Assets/Game/Vegetation/Preview/DynamicGrassDemo.unity' }
    if ($RebuildWeapons) { $taskPublish += @('Assets/Game/Weapons','Assets/Art/Weapons/Prefabs','Assets/Art/Weapons/Profiles','Assets/Audio') }
    foreach ($relative in $taskPublish) {
        $source = Join-Path $taskStage $relative
        $target = Join-Path $taskRoot $relative
        if (Test-Path -LiteralPath $source -PathType Container) {
            New-Item -ItemType Directory -Force -Path $target | Out-Null
            foreach ($file in Get-ChildItem -LiteralPath $source -Recurse -File) {
                $suffix = $file.FullName.Substring($source.Length + 1)
                $destination = Join-Path $target $suffix
                if ($file.Extension -eq '.meta' -and (Test-Path -LiteralPath $destination)) {
                    $oldGuid = (Select-String -LiteralPath $destination -Pattern '^guid: ').Line
                    $newGuid = (Select-String -LiteralPath $file.FullName -Pattern '^guid: ').Line
                    if ($oldGuid -ne $newGuid) { throw "GUID mismatch: $relative/$suffix" }
                }
            }
            & robocopy $source $target /E /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
            if ($LASTEXITCODE -ge 8) { throw "Could not publish $relative." }
        } else { Copy-Item -LiteralPath $source -Destination $target -Force }
        if (-not (Test-Path -LiteralPath "$target.meta")) { Copy-Item -LiteralPath "$source.meta" -Destination "$target.meta" }
    }
    Copy-Item -LiteralPath "$taskStage/ProjectSettings/EditorBuildSettings.asset" -Destination "$taskRoot/ProjectSettings/EditorBuildSettings.asset" -Force
    # Only new metadata from this feature is copied; existing project settings and code are untouched.
    foreach ($relative in @('Assets/Code/Appearance','Assets/Editor/Appearance')) {
        $source = Join-Path $taskStage $relative
        foreach ($file in Get-ChildItem -LiteralPath $source -Recurse -File -Filter '*.meta') {
            $destination = Join-Path $taskRoot $file.FullName.Substring($taskStage.Length + 1)
            if (-not (Test-Path -LiteralPath $destination)) { Copy-Item -LiteralPath $file.FullName -Destination $destination }
        }
        $target = Join-Path $taskRoot $relative
        if (-not (Test-Path -LiteralPath "$target.meta")) { Copy-Item -LiteralPath "$source.meta" -Destination "$target.meta" }
    }
}
Write-Output "Appearance build validated. CopyBack=$CopyBack; TestsSkipped=$SkipTests"
