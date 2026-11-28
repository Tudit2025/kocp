param(
    [string]$UnityExecutable = 'C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe',
    [string]$SourceDirectory = $PSScriptRoot
)
$ErrorActionPreference = 'Stop'
$workspacePath = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..')).Path
$sourceFile = Join-Path (Resolve-Path -LiteralPath $SourceDirectory).Path 'mesh.json'
$sourceConfig = Get-Content -LiteralPath $sourceFile -Raw | ConvertFrom-Json
$outputFolder = if ($sourceConfig.outputFolder) { $sourceConfig.outputFolder } else { 'Assets/Art/Characters/Prototype01' }
if (-not $outputFolder.StartsWith('Assets/Art/Characters/') -or $outputFolder.Contains('..')) {
    throw 'Character output must stay inside Assets/Art/Characters.'
}
$buildProject = Join-Path $PSScriptRoot '.build\CharacterAuthoring'
$logPath = Join-Path $PSScriptRoot '.build\unity-build.log'
$editorDirectory = Join-Path $buildProject 'Assets\Editor'
$packageDirectory = Join-Path $buildProject 'Packages'
$settingsDirectory = Join-Path $buildProject 'ProjectSettings'
New-Item -ItemType Directory -Force -Path $editorDirectory,$packageDirectory,$settingsDirectory | Out-Null
Copy-Item -LiteralPath (Join-Path $workspacePath 'Assets\Editor\Characters\CharacterPrototypeBuilder.cs') -Destination $editorDirectory
# Reuse the same mesh authoring source and channel convention without pulling gameplay into this standalone builder.
foreach ($relative in @('Assets\Code\ProceduralAnimation\Editor\HandCurlAuthoring.cs','Assets\Code\ProceduralAnimation\Runtime\Core\HandShapeChannels.cs')) {
    Copy-Item -LiteralPath (Join-Path $workspacePath $relative) -Destination $editorDirectory -Force
}
Copy-Item -LiteralPath (Join-Path $workspacePath 'ProjectSettings\ProjectVersion.txt') -Destination $settingsDirectory
$existingAssets = Join-Path $workspacePath $outputFolder
$stagedParent = Join-Path $buildProject 'Assets\Art\Characters'
if (Test-Path -LiteralPath $existingAssets) {
    New-Item -ItemType Directory -Force -Path $stagedParent | Out-Null
    Copy-Item -LiteralPath $existingAssets -Destination $stagedParent -Recurse -Force
}
$manifestText = '{"dependencies":{"com.unity.render-pipelines.universal":"17.3.0"}}'
[System.IO.File]::WriteAllText((Join-Path $packageDirectory 'manifest.json'), $manifestText)
$unityArguments = @('-batchmode','-nographics','-projectPath',('"' + $buildProject + '"'),'-executeMethod','Kocp.CharacterPrototype.Editor.CharacterPrototypeBuilder.BuildBatch','-characterPrototypeSource',('"' + $sourceFile + '"'),'-logFile',('"' + $logPath + '"'))
$process = Start-Process -FilePath $UnityExecutable -ArgumentList $unityArguments -WindowStyle Hidden -PassThru
$process.WaitForExit()
if ($process.ExitCode -ne 0) {
    Get-Content -LiteralPath $logPath -Tail 100
    throw "Unity prototype build failed with exit code $($process.ExitCode)."
}
$assetSource = Join-Path $buildProject $outputFolder
$assetDestination = Join-Path $workspacePath $outputFolder
$validation = Get-Content -LiteralPath (Join-Path $assetSource 'UnityValidation.json') -Raw | ConvertFrom-Json
if (-not $validation.humanoidAvatarValid -or -not $validation.bakedBindPoseMatchesSource -or $validation.triangles -gt 1000) {
    throw 'Unity validation did not pass.'
}
# Validate all existing GUIDs before copying any generated asset.
Get-ChildItem -LiteralPath $assetSource -Recurse -File | ForEach-Object {
    $relative = $_.FullName.Substring($assetSource.Length + 1)
    $target = Join-Path $assetDestination $relative
    if ($_.Extension -eq '.meta' -and (Test-Path -LiteralPath $target)) {
        $oldGuid = (Select-String -LiteralPath $target -Pattern '^guid: ').Line
        $newGuid = (Select-String -LiteralPath $_.FullName -Pattern '^guid: ').Line
        if ($oldGuid -ne $newGuid) {
            throw "Existing asset GUID differs; rebuild inside Unity using Tools/KOCP/Characters/Rebuild Prototype 01: $relative"
        }
    }
}
Get-ChildItem -LiteralPath $assetSource -Recurse -File | ForEach-Object {
    $relative = $_.FullName.Substring($assetSource.Length + 1)
    $target = Join-Path $assetDestination $relative
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
    Copy-Item -LiteralPath $_.FullName -Destination $target -Force
}
Get-Content -LiteralPath (Join-Path $assetDestination 'UnityValidation.json')
