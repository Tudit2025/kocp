param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/SystemRefactorValidation'
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage -RelativePaths @(
    'Assets', 'Packages', 'ProjectSettings',
    'Tools/PixelMaterials/materials.json', 'Tools/CharacterSurfaces/surfaces.json'
)
New-Item -ItemType Directory -Force -Path "$taskStage/Assets/Editor/ArchitectureCheck","$taskRoot/Logs/Architecture" | Out-Null
Copy-Item -LiteralPath "$PSScriptRoot/WeaponBuildCheck.cs" -Destination "$taskStage/Assets/Editor/ArchitectureCheck/WeaponBuildCheck.cs" -Force
$taskLog = Join-Path $taskRoot 'Logs/Architecture/WeaponBuildCheck.log'
$taskArguments = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),
    '-executeMethod','Kocp.Architecture.Editor.WeaponBuildCheck.Run',
    '-weaponSourceRoot',('"'+$taskRoot+'/Tools/Weapons"'),'-logFile',('"'+$taskLog+'"'))
$taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArguments -WindowStyle Hidden -PassThru -Wait
if ($taskProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $taskLog -SimpleMatch 'WEAPON_BUILD_BOUNDARIES_OK' -Quiet)) {
    Get-Content -LiteralPath $taskLog -Tail 70
    throw "Weapon build boundary verification failed: $taskLog"
}
Write-Output "PASS: weapon generators preserved authored tuning and gameplay did not alter geometry. Log: $taskLog"
