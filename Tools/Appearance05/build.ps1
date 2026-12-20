param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [switch]$CopyBack,
    [switch]$SkipTests
)
$ErrorActionPreference = 'Stop'
$wardrobeRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$wardrobeStage = Join-Path $wardrobeRoot 'Temp/Appearance05Bake'
$wardrobeOutput = Join-Path $wardrobeRoot 'output/appearance05'
$wardrobePublished = @('Assets/Art/Characters/Appearance05','Assets/Game/Appearance05','Assets/Scenes/AppearanceWardrobe.unity','Assets/Art/PixelMaterials/CharacterSurfaces','Assets/Art/PixelMaterials/Materials/Character','Assets/Art/Characters/Body05/Body05_Mesh.asset')
$wardrobeBefore = @{}
foreach ($relative in $wardrobePublished) {
    $target = Join-Path $wardrobeRoot $relative
    if (Test-Path -LiteralPath $target) {
        Get-ChildItem -LiteralPath $target -Recurse -File | ForEach-Object { $wardrobeBefore[$_.FullName] = (Get-FileHash -LiteralPath $_.FullName).Hash }
    }
}
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $wardrobeRoot -StageRoot $wardrobeStage -RelativePaths @('Assets','Packages','ProjectSettings','Tools/Appearance05/clothes.json','Tools/CharacterSurfaces/surfaces.json')
New-Item -ItemType Directory -Force -Path $wardrobeOutput | Out-Null
$wardrobeLog = Join-Path $wardrobeOutput 'UnityBuild.log'
$wardrobeArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$wardrobeStage+'"'),'-executeMethod','Kocp.Appearance.Editor.Body05AppearanceBuilder.BuildBatch','-logFile',('"'+$wardrobeLog+'"'))
$wardrobeProcess = Start-Process -FilePath $Unity -ArgumentList $wardrobeArgs -WindowStyle Hidden -PassThru -Wait
if ($wardrobeProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $wardrobeLog -SimpleMatch 'APPEARANCE05_OK' -Quiet)) { throw "Body05 wardrobe build failed: $wardrobeLog" }
if (-not $SkipTests) {
    $wardrobeResults = Join-Path $wardrobeOutput 'TestResults.xml'
    $wardrobeArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$wardrobeStage+'"'),'-runTests','-testPlatform','EditMode','-testFilter','Kocp.Appearance.Tests.Body05AppearanceTests;Kocp.Appearance.Tests.Body05WardrobePlayTests;Kocp.Appearance.Tests.Prototype03AppearanceTests;Kocp.Appearance.Tests.CharacterSurfaceTests;Kocp.Appearance.Tests.CharacterRenderingTests;Kocp.Appearance.Tests.ClothingMaterialTests','-testResults',('"'+$wardrobeResults+'"'),'-logFile',('"'+$wardrobeOutput+'/UnityTests.log"'))
    $wardrobeProcess = Start-Process -FilePath $Unity -ArgumentList $wardrobeArgs -WindowStyle Hidden -PassThru -Wait
    if ($wardrobeProcess.ExitCode -ne 0) { throw 'Body05 wardrobe tests failed.' }
    [xml]$wardrobeXml = Get-Content -LiteralPath $wardrobeResults
    if ($wardrobeXml.'test-run'.result -ne 'Passed') { throw 'Body05 wardrobe test assertions failed.' }
}
Copy-Item -Path (Join-Path $wardrobeStage 'output/appearance05/*') -Destination $wardrobeOutput -Force
if ($CopyBack) {
    foreach ($entry in $wardrobeBefore.GetEnumerator()) {
        if ((Get-FileHash -LiteralPath $entry.Key).Hash -ne $entry.Value) { throw "Concurrent edit detected: $($entry.Key)" }
    }
    foreach ($relative in $wardrobePublished) {
        $source = Join-Path $wardrobeStage $relative; $target = Join-Path $wardrobeRoot $relative
        $files = @(Get-ChildItem -LiteralPath $source -Recurse -File -Filter '*.meta')
        if (Test-Path -LiteralPath "$source.meta") { $files += Get-Item -LiteralPath "$source.meta" }
        foreach ($file in $files) {
            $destination = Join-Path $wardrobeRoot $file.FullName.Substring($wardrobeStage.Length + 1)
            if ((Test-Path -LiteralPath $destination) -and (Select-String -LiteralPath $destination -Pattern '^guid: ').Line -ne (Select-String -LiteralPath $file.FullName -Pattern '^guid: ').Line) { throw "GUID mismatch: $destination" }
        }
    }
    foreach ($relative in $wardrobePublished) {
        $source = Join-Path $wardrobeStage $relative; $target = Join-Path $wardrobeRoot $relative
        if (Test-Path -LiteralPath $source -PathType Container) {
            New-Item -ItemType Directory -Force -Path $target | Out-Null
            & robocopy $source $target /E /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
            if ($LASTEXITCODE -ge 8) { throw "Could not publish $relative" }
        } else { Copy-Item -LiteralPath $source -Destination $target -Force }
        if (-not (Test-Path -LiteralPath "$target.meta")) { Copy-Item -LiteralPath "$source.meta" -Destination "$target.meta" }
    }
    foreach ($relative in @('Assets/Editor/Appearance','Assets/Code/Appearance','Assets/Art/PixelMaterials/Shaders')) {
        foreach ($file in Get-ChildItem -LiteralPath (Join-Path $wardrobeStage $relative) -Recurse -File -Filter '*.meta') {
            $destination = Join-Path $wardrobeRoot $file.FullName.Substring($wardrobeStage.Length + 1)
            if (-not (Test-Path -LiteralPath $destination)) { Copy-Item -LiteralPath $file.FullName -Destination $destination }
        }
    }
}
Get-Content -LiteralPath (Join-Path $wardrobeOutput 'build-report.json')
