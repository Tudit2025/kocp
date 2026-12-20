param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [switch]$CopyBack
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = Join-Path $taskRoot 'Temp/SkillPrototypeBuild'
$taskOutput = Join-Path $taskRoot 'output/Skills'
$taskLog = Join-Path $taskRoot 'Logs/Skills/build.log'
New-Item -ItemType Directory -Force -Path (Split-Path $taskLog),$taskOutput | Out-Null
$protectedPaths = @('Assets/Art/VisualThemes','Assets/Art/PixelMaterials','Assets/Art/Skills','Assets/Editor/Skills')
function Snapshot {
    $result = @{}
    foreach ($relative in $protectedPaths) {
        $full = Join-Path $taskRoot $relative
        if (Test-Path -LiteralPath $full) {
            Get-ChildItem -LiteralPath $full -File -Recurse | ForEach-Object { $result[$_.FullName] = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
        }
    }
    return $result
}
$before = Snapshot
. (Join-Path $taskRoot 'Tools/Unity/StageProject.ps1')
$paths = @('Assets/Editor/Skills','Assets/Art/VisualThemes','Assets/Art/PixelMaterials','Assets/Settings','Packages','ProjectSettings')
if (Test-Path -LiteralPath (Join-Path $taskRoot 'Assets/Art/Skills')) { $paths += 'Assets/Art/Skills' }
Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage -RelativePaths $paths
$taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-executeMethod','Kocp.Skills.Editor.SkillPrototypeBuilder.BuildBatch','-skillOutput',('"'+$taskOutput+'"'),'-logFile',('"'+$taskLog+'"'))
$taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru
$taskProcess.WaitForExit()
if ($taskProcess.ExitCode -ne 0) { throw "Unity build failed: $taskLog" }
if (-not (Select-String -LiteralPath $taskLog -SimpleMatch 'SKILL_PROTOTYPES_OK' -Quiet)) { throw 'Build completion marker missing.' }
$after = Snapshot
if ($before.Count -ne $after.Count) { throw 'Source file set changed during build; copy-back aborted.' }
foreach ($path in $before.Keys) { if ($after[$path] -ne $before[$path]) { throw "Concurrent source edit: $path" } }
if ($CopyBack) {
    Copy-Item -LiteralPath "$taskStage/Assets/Art/Skills" -Destination "$taskRoot/Assets/Art" -Recurse -Force
    Copy-Item -LiteralPath "$taskStage/Assets/Art/Skills.meta" -Destination "$taskRoot/Assets/Art/Skills.meta" -Force
    Get-ChildItem -LiteralPath "$taskStage/Assets/Editor/Skills" -Filter '*.meta' -File | ForEach-Object {
        $destination = Join-Path "$taskRoot/Assets/Editor/Skills" $_.Name
        if (-not (Test-Path -LiteralPath $destination)) { Copy-Item -LiteralPath $_.FullName -Destination $destination }
    }
    if (-not (Test-Path -LiteralPath "$taskRoot/Assets/Editor/Skills.meta")) { Copy-Item -LiteralPath "$taskStage/Assets/Editor/Skills.meta" -Destination "$taskRoot/Assets/Editor/Skills.meta" }
    & python (Join-Path $PSScriptRoot 'review.py')
    if ($LASTEXITCODE -ne 0) { throw 'Review catalog validation failed.' }
}
Write-Output "Six skill prototypes validated. CopyBack=$CopyBack. Renders: $taskOutput"
