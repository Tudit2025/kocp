param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/WeaponBake',
    [switch]$CopyBack
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
if (-not $taskStage.StartsWith(($taskRoot + [IO.Path]::DirectorySeparatorChar), [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Staging must remain inside this workspace.'
}
if ($taskStage -eq $taskRoot) { throw 'Staging cannot be the live Unity project.' }
New-Item -ItemType Directory -Force -Path $taskStage, "$taskStage/Assets/Art", "$taskStage/Assets/Editor", "$taskStage/Assets/Code/ProceduralAnimation" | Out-Null
foreach ($folder in @('Packages','ProjectSettings')) {
    Copy-Item -LiteralPath "$taskRoot/$folder" -Destination $taskStage -Recurse -Force
}
foreach ($folder in @('PixelMaterials','Weapons')) {
    Copy-Item -LiteralPath "$taskRoot/Assets/Art/$folder" -Destination "$taskStage/Assets/Art" -Recurse -Force
    if (Test-Path "$taskRoot/Assets/Art/$folder.meta") { Copy-Item -LiteralPath "$taskRoot/Assets/Art/$folder.meta" -Destination "$taskStage/Assets/Art" -Force }
}
foreach ($folder in @('MapProps','PixelMaterials','Weapons')) {
    Copy-Item -LiteralPath "$taskRoot/Assets/Editor/$folder" -Destination "$taskStage/Assets/Editor" -Recurse -Force
    if (Test-Path "$taskRoot/Assets/Editor/$folder.meta") { Copy-Item -LiteralPath "$taskRoot/Assets/Editor/$folder.meta" -Destination "$taskStage/Assets/Editor" -Force }
}
Copy-Item -LiteralPath "$taskRoot/Assets/Settings" -Destination "$taskStage/Assets" -Recurse -Force
Copy-Item -LiteralPath "$taskRoot/Assets/Code/WeaponAssets" -Destination "$taskStage/Assets/Code" -Recurse -Force
Copy-Item -LiteralPath "$taskRoot/Assets/Code/WeaponGameplay" -Destination "$taskStage/Assets/Code" -Recurse -Force
Copy-Item -LiteralPath "$taskRoot/Assets/Code/ProceduralAnimation/Runtime" -Destination "$taskStage/Assets/Code/ProceduralAnimation" -Recurse -Force
Copy-Item -LiteralPath "$taskRoot/Assets/Code/ProceduralAnimation/Samples" -Destination "$taskStage/Assets/Code/ProceduralAnimation" -Recurse -Force
New-Item -ItemType Directory -Force -Path "$taskRoot/Logs" | Out-Null
$taskLog = "$taskRoot/Logs/WeaponAssetBake.log"
$taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-executeMethod','Kocp.Weapons.Editor.WeaponLibraryBuilder.BuildBatch','-weaponSourceRoot',('"'+$taskRoot+'/Tools/Weapons"'),'-logFile',('"'+$taskLog+'"'))
$taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
if ($taskProcess.ExitCode -ne 0) { throw "Unity failed: inspect $taskLog" }
if (-not (Select-String -LiteralPath $taskLog -SimpleMatch 'WEAPONS_OK' -Quiet)) { throw 'Build completion marker missing.' }
if ($CopyBack) {
    Copy-Item -LiteralPath "$taskStage/Assets/Art/Weapons" -Destination "$taskRoot/Assets/Art" -Recurse -Force
    Copy-Item -LiteralPath "$taskStage/Assets/Art/Weapons.meta" -Destination "$taskRoot/Assets/Art" -Force
    foreach ($folder in @('Code/WeaponAssets','Editor/Weapons')) {
        Get-ChildItem -LiteralPath "$taskStage/Assets/$folder" -Filter '*.meta' -File | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination "$taskRoot/Assets/$folder" -Force
        }
        Copy-Item -LiteralPath "$taskStage/Assets/$folder.meta" -Destination "$taskRoot/Assets/$folder.meta" -Force
    }
}
Write-Output "Weapon assets built in $taskStage. CopyBack=$CopyBack"
