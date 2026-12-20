param([string]$Unity='C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe', [switch]$CopyBack, [switch]$SkipBuild)
$ErrorActionPreference='Stop'
$taskWorkspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage=Join-Path $taskWorkspace 'Temp/Slot23Validation'
$taskLog=Join-Path $taskWorkspace 'Logs/Slot23/Build.log'
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $taskLog) | Out-Null
. (Join-Path $taskWorkspace 'Tools/Unity/StageProject.ps1')
if(-not $SkipBuild){
Sync-UnityProjectStage -WorkspaceRoot $taskWorkspace -StageRoot $taskStage
$taskProcess=Start-Process -FilePath $Unity -ArgumentList @('-batchmode','-force-d3d11','-job-worker-count','2','-projectPath',('"'+$taskStage+'"'),'-executeMethod','Kocp.Weapons.Editor.Slot23WeaponBuilder.BuildBatch','-logFile',('"'+$taskLog+'"')) -WindowStyle Hidden -PassThru -Wait
if($taskProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $taskLog -Pattern 'SLOT23_BUILD_OK' -Quiet)){Get-Content -LiteralPath $taskLog -Tail 45;throw "Slot 2/3 build failed: $taskLog"}
}
if($CopyBack){
    $taskIds=@('glock18','m9a3','sw686','m72','nlaw','chinalake','m32a1','r10','repeater')
    $taskAssets=foreach($taskId in $taskIds){
        "Assets/Art/Weapons/Meshes/SM_$taskId.asset"
        "Assets/Art/Weapons/Prefabs/W_$taskId.prefab"
        "Assets/Art/Weapons/Profiles/WP_$taskId.asset"
        "Assets/Game/Weapons/Definitions/WD_$taskId.asset"
        "Assets/Resources/CombatHud/Weapons/$taskId.png"
    }
    $taskAssets+=@('Assets/Art/Weapons/Slot23BuildReport.json','Assets/Game/Weapons/WeaponCatalog.asset','Assets/Game/Weapons/Player_Weapons.prefab','Assets/Scenes/CharacterDemo.unity','Assets/Scenes/ParkPrototype03.unity')
    foreach($taskAsset in $taskAssets){
        $taskDestination=Join-Path $taskWorkspace $taskAsset
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $taskDestination) | Out-Null
        Copy-Item -LiteralPath (Join-Path $taskStage $taskAsset) -Destination $taskDestination -Force
        if(Test-Path -LiteralPath (Join-Path $taskStage ($taskAsset+'.meta'))){Copy-Item -LiteralPath (Join-Path $taskStage ($taskAsset+'.meta')) -Destination ($taskDestination+'.meta') -Force}
    }
    foreach($taskFolder in @('Assets/Art/Weapons/Preview/Slot23','Assets/Audio/Weapons/Slot23')){
        $taskDestination=Join-Path $taskWorkspace $taskFolder
        New-Item -ItemType Directory -Force -Path $taskDestination | Out-Null
        Copy-Item -Path (Join-Path (Join-Path $taskStage $taskFolder) '*') -Destination $taskDestination -Force
    }
    # Importer-generated metadata only: never copy scripts or unrelated scene assets from the stage.
    foreach($taskFolder in @('Assets/Code','Assets/Editor','Assets/Audio/Weapons','Assets/Art/Weapons/Preview')){
        Get-ChildItem -LiteralPath (Join-Path $taskStage $taskFolder) -Filter '*.meta' -File -Recurse | ForEach-Object {
            $taskRelative=$_.FullName.Substring($taskStage.Length+1)
            $taskDestination=Join-Path $taskWorkspace $taskRelative
            if(-not (Test-Path -LiteralPath $taskDestination) -and (Test-Path -LiteralPath $taskDestination.Substring(0,$taskDestination.Length-5))){Copy-Item -LiteralPath $_.FullName -Destination $taskDestination}
        }
    }
}
Write-Output "SLOT23 build passed. CopyBack=$CopyBack"
