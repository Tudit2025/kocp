param(
    [string]$UnityExecutable = 'C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe',
    [string]$SourceDirectory = (Join-Path $PSScriptRoot '../CharacterPrototype03')
)
$ErrorActionPreference = 'Stop'
$workspacePath = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..')).Path
$sourceFile = Join-Path (Resolve-Path -LiteralPath $SourceDirectory).Path 'mesh.json'
$sourceConfig = Get-Content -LiteralPath $sourceFile -Raw | ConvertFrom-Json
$triangleBudget = if ($sourceConfig.triangleBudget -gt 0) { [int]$sourceConfig.triangleBudget } else { 1000 }
$outputFolder = if ($sourceConfig.outputFolder) { $sourceConfig.outputFolder } else { 'Assets/Art/Characters/Prototype03' }
if (-not $outputFolder.StartsWith('Assets/Art/Characters/') -or $outputFolder.Contains('..')) {
    throw 'Character output must stay inside Assets/Art/Characters.'
}
if ($sourceConfig.name -ne 'Prototype03') { throw 'Only Prototype03 is supported; historical geometry modules are authoring dependencies only.' }
$buildProject = Join-Path $workspacePath 'Temp/CharacterAuthoring'
$logPath = Join-Path $workspacePath 'Logs/CharacterAuthoring.log'
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $logPath) | Out-Null
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $workspacePath -StageRoot $buildProject
$unityArguments = @('-batchmode','-force-d3d11','-projectPath',('"' + $buildProject + '"'),'-executeMethod','Kocp.CharacterPrototype.Editor.CharacterPrototypeBuilder.BuildBatch','-characterPrototypeSource',('"' + $sourceFile + '"'),'-logFile',('"' + $logPath + '"'))
$process = Start-Process -FilePath $UnityExecutable -ArgumentList $unityArguments -WindowStyle Hidden -PassThru
$process.WaitForExit()
if ($process.ExitCode -ne 0) {
    Get-Content -LiteralPath $logPath -Tail 100
    throw "Unity prototype build failed with exit code $($process.ExitCode)."
}
$assetSource = Join-Path $buildProject $outputFolder
$assetDestination = Join-Path $workspacePath $outputFolder
$validation = Get-Content -LiteralPath (Join-Path $assetSource 'UnityValidation.json') -Raw | ConvertFrom-Json
if (-not $validation.humanoidAvatarValid -or -not $validation.bakedBindPoseMatchesSource -or -not $validation.posedMeshFinite -or $validation.triangles -gt $triangleBudget) {
    throw 'Unity validation did not pass.'
}
if (($sourceConfig.metricUV -and -not $validation.metricUVValid) -or ($sourceConfig.handShapes -and -not $validation.handShapesValid)) {
    throw 'Metric UV or hand shape validation did not pass.'
}
if (-not (Test-Path -LiteralPath ($assetDestination + '.meta'))) {
    Copy-Item -LiteralPath ($assetSource + '.meta') -Destination ($assetDestination + '.meta')
}
# Validate all existing GUIDs before copying any generated asset.
Get-ChildItem -LiteralPath $assetSource -Recurse -File | ForEach-Object {
    $relative = $_.FullName.Substring($assetSource.Length + 1)
    $target = Join-Path $assetDestination $relative
    if ($_.Extension -eq '.meta' -and (Test-Path -LiteralPath $target)) {
        $oldGuid = (Select-String -LiteralPath $target -Pattern '^guid: ').Line
        $newGuid = (Select-String -LiteralPath $_.FullName -Pattern '^guid: ').Line
        if ($oldGuid -ne $newGuid) {
            throw "Existing asset GUID differs; rebuild inside Unity using Tools/KOCP/Characters/Rebuild Prototype 03: $relative"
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
