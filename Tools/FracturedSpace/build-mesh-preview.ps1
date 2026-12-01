param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/FracturedMeshValidation',
    [switch]$CopyBack,
    [switch]$CaptureOnly,
    [switch]$WorldSpace,
    [switch]$IsolatedVisuals
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
if ($WorldSpace) {
    if (-not $CaptureOnly -or -not (Test-Path -LiteralPath "$taskRoot/Temp/FracturedWorldShards.rgba")) {
        & python (Join-Path $PSScriptRoot 'generate-world-shards.py')
        if ($LASTEXITCODE -ne 0) { throw 'World shard baking failed.' }
    }
} elseif (-not $CaptureOnly) {
    & python (Join-Path $PSScriptRoot 'generate-shards.py')
    if ($LASTEXITCODE -ne 0) { throw 'Shard data baking failed.' }
}
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
if ($IsolatedVisuals) {
    Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage -RelativePaths @(
        'Assets/Art/VisualThemes', 'Assets/Editor/VisualThemes', 'Assets/Game/VisualThemes',
        'Assets/Settings', 'Assets/Code/Appearance/Runtime', 'Packages', 'ProjectSettings')
} else {
    Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage
}
New-Item -ItemType Directory -Force -Path "$taskRoot/Logs" | Out-Null
$taskLog = "$taskRoot/Logs/FracturedMeshPreview.log"
$taskMethod = if ($CaptureOnly) { 'CaptureBatch' } else { 'BuildBatch' }
$taskClass = 'Kocp.VisualThemes.Editor.FracturedGlassPreview'
if ($WorldSpace) { $taskClass = 'Kocp.VisualThemes.Editor.FracturedWorldPreview'; $taskMethod = 'BuildBatch' }
$taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),
    '-executeMethod',($taskClass+'.'+$taskMethod),
    '-fractureOutput',('"'+$taskRoot+'/Tools/FracturedSpace"'),'-logFile',('"'+$taskLog+'"'))
if ($WorldSpace) { $taskArgs += @('-worldShardData',('"'+$taskRoot+'/Temp/FracturedWorldShards.rgba"')) }
$taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
if ($taskProcess.ExitCode -ne 0) { throw "Unity failed: inspect $taskLog" }
if (-not (Select-String -LiteralPath $taskLog -SimpleMatch 'FRACTURED_MESH_PREVIEW_OK' -Quiet)) { throw 'Completion marker missing.' }
if ($WorldSpace) {
    & python (Join-Path $PSScriptRoot 'verify-world-preview.py')
    if ($LASTEXITCODE -ne 0) { throw 'World-space render verification failed; assets were not copied back.' }
}
if ($CopyBack) {
    foreach ($parent in @('Art', 'Game')) {
        Copy-Item -LiteralPath "$taskStage/Assets/$parent/VisualThemes" -Destination "$taskRoot/Assets/$parent" -Recurse -Force
        Copy-Item -LiteralPath "$taskStage/Assets/$parent/VisualThemes.meta" -Destination "$taskRoot/Assets/$parent/VisualThemes.meta" -Force
    }
}
Write-Output "Mesh materials and preview built. CopyBack=$CopyBack"
