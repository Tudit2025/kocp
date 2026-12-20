param([switch]$CopyBack)
$ErrorActionPreference = 'Stop'
$bodyWorkspace = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$bodyStage = Join-Path $bodyWorkspace 'Temp/Body05Authoring'
$bodyArt = 'Assets/Art/Characters/Body05'
$bodyOutput = Join-Path $bodyWorkspace 'output/character-body05'
$bodyBefore = @{}
Get-ChildItem -LiteralPath (Join-Path $bodyWorkspace $bodyArt) -File | ForEach-Object { $bodyBefore[$_.FullName] = (Get-FileHash -LiteralPath $_.FullName).Hash }
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $bodyWorkspace -StageRoot $bodyStage -RelativePaths @(
    'Assets/Editor/Characters/Body05Builder.cs',
    'Assets/Art/Characters/Body05',
    'Assets/Art/PixelMaterials/Materials/Character/M_Skin_Medium.mat',
    'Assets/Art/PixelMaterials/Shaders/CharacterPixelSurface.shader',
    'Assets/Art/PixelMaterials/CharacterSurfaces',
    'Assets/Code/Appearance/Runtime/AppearanceSurfaceProfile.cs',
    'Assets/Code/Appearance/Runtime/AppearanceSurfaceLibrary.cs',
    'Assets/Code/ProceduralAnimation/Editor/HandCurlAuthoring.cs',
    'Assets/Code/ProceduralAnimation/Runtime/Core/HandShapeChannels.cs',
    'Tools/CharacterBody05/body.json', 'Packages', 'ProjectSettings'
)
New-Item -ItemType Directory -Force -Path $bodyOutput | Out-Null
$bodyLog = Join-Path $bodyOutput 'UnityBuild.log'
$bodyUnity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe'
$bodyArgs = @('-batchmode','-nographics','-projectPath',('"'+$bodyStage+'"'),'-executeMethod','Kocp.Characters.Editor.Body05Builder.BuildBatch','-logFile',('"'+$bodyLog+'"'))
$bodyProcess = Start-Process -FilePath $bodyUnity -ArgumentList $bodyArgs -WindowStyle Hidden -PassThru -Wait
if ($bodyProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $bodyLog -SimpleMatch 'BODY05_BUILD_OK' -Quiet)) { throw "Body05 Unity build failed: $bodyLog" }
Copy-Item -LiteralPath (Join-Path $bodyStage 'output/character-body05/unity-report.json') -Destination $bodyOutput -Force
if ($CopyBack) {
    foreach ($bodyEntry in $bodyBefore.GetEnumerator()) {
        if ((Get-FileHash -LiteralPath $bodyEntry.Key).Hash -ne $bodyEntry.Value) { throw "Concurrent edit detected: $($bodyEntry.Key)" }
    }
    foreach ($bodyName in @('Body05_Mesh.asset','Body05_Avatar.asset','Body05.prefab')) {
        $bodySource = Join-Path $bodyStage "$bodyArt/$bodyName"
        $bodyTarget = Join-Path $bodyWorkspace "$bodyArt/$bodyName"
        if (Test-Path -LiteralPath "$bodyTarget.meta") {
            if ((Select-String -LiteralPath "$bodyTarget.meta" -Pattern '^guid: ').Line -ne (Select-String -LiteralPath "$bodySource.meta" -Pattern '^guid: ').Line) { throw "GUID mismatch: $bodyName" }
        }
        Copy-Item -LiteralPath $bodySource -Destination $bodyTarget -Force
        Copy-Item -LiteralPath "$bodySource.meta" -Destination "$bodyTarget.meta" -Force
    }
    foreach ($bodyRelative in @('Assets/Art/Characters/Body05.meta','Assets/Art/Characters/Body05/Body05.obj.meta','Assets/Art/Characters/Body05/Body05.glb.meta','Assets/Editor/Characters/Body05Builder.cs.meta')) {
        $bodyDestination = Join-Path $bodyWorkspace $bodyRelative
        if (-not (Test-Path -LiteralPath $bodyDestination)) { Copy-Item -LiteralPath (Join-Path $bodyStage $bodyRelative) -Destination $bodyDestination }
    }
    foreach ($bodyMeta in Get-ChildItem -LiteralPath (Join-Path $bodyStage $bodyArt) -File -Filter '*.meta') {
        $bodyMetaDestination = Join-Path $bodyWorkspace "$bodyArt/$($bodyMeta.Name)"
        if (-not (Test-Path -LiteralPath $bodyMetaDestination) -and (Test-Path -LiteralPath ($bodyMetaDestination.Substring(0,$bodyMetaDestination.Length-5)))) {
            Copy-Item -LiteralPath $bodyMeta.FullName -Destination $bodyMetaDestination
        }
    }
}
Get-Content -LiteralPath (Join-Path $bodyOutput 'unity-report.json')
