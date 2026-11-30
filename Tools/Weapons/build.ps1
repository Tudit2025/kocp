param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/WeaponBake',
    [switch]$CopyBack
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage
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
