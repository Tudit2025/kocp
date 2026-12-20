param([string]$Unity='C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',[switch]$CopyBack,[switch]$ResumePlayCheck)
$ErrorActionPreference='Stop'
$taskRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage=Join-Path $taskRoot 'Temp/SkillRuntimeBuild'
$taskLogs=Join-Path $taskRoot 'Logs/Skills/Runtime'
New-Item -ItemType Directory -Force -Path $taskLogs | Out-Null
$taskProtected=@('Assets/Code/Skills','Assets/Editor/Skills','Assets/Game/Skills','Assets/Scenes/CharacterDemo.unity','Assets/Code/PlayerControl/Runtime/WeaponGameInput.cs')
function Snapshot {
    $result=@{}
    foreach($relative in $taskProtected){$p=Join-Path $taskRoot $relative;if(Test-Path -LiteralPath $p){Get-ChildItem -LiteralPath $p -File -Recurse | ForEach-Object{$result[$_.FullName]=(Get-FileHash -LiteralPath $_.FullName).Hash}}}
    return $result
}
$before=Snapshot
. (Join-Path $taskRoot 'Tools/Unity/StageProject.ps1')
if(-not $ResumePlayCheck){Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage}
else {
    # Only a smoke-harness adjustment can reuse a passing test result. Verify all
    # runtime/test source and assembly inputs, plus the generated scene's source.
    $checkFiles=@(Get-ChildItem -LiteralPath "$taskRoot/Assets/Code" -Recurse -File | Where-Object {$_.Extension -in @('.cs','.asmdef')})
    $checkFiles+=Get-Item -LiteralPath "$taskRoot/Assets/Scenes/CharacterDemo.unity"
    foreach($file in $checkFiles){
        $staged=Join-Path $taskStage $file.FullName.Substring($taskRoot.Length+1)
        if(-not(Test-Path -LiteralPath $staged) -or (Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $staged).Hash){throw "Cannot reuse validation after source change: $($file.FullName)"}
    }
    Copy-Item -LiteralPath "$taskRoot/Assets/Editor/Skills/SkillRuntimeSmoke.cs" -Destination "$taskStage/Assets/Editor/Skills/SkillRuntimeSmoke.cs" -Force
}
function RunUnity([string[]]$arguments,[string]$log){
    $taskArgs=@('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-logFile',('"'+$log+'"'))+$arguments
    $process=Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru
    $process.WaitForExit();if($process.ExitCode -ne 0){throw "Unity failed: $log"}
}
if(-not $ResumePlayCheck){RunUnity @('-executeMethod','Kocp.Skills.Editor.SkillRuntimeBuilder.BuildBatch') (Join-Path $taskLogs 'Build.log')}
if(-not (Select-String -LiteralPath (Join-Path $taskLogs 'Build.log') -SimpleMatch 'SKILL_RUNTIME_BUILD_OK' -Quiet)){throw 'Missing build completion marker'}
$results=Join-Path $taskLogs 'Tests.xml'
if(-not $ResumePlayCheck){RunUnity @('-runTests','-testPlatform','EditMode','-testFilter','Kocp.Skills.Tests;Kocp.WeaponGameplay.Tests.WeaponPointerTests','-testResults',('"'+$results+'"')) (Join-Path $taskLogs 'Tests.log')}
[xml]$report=Get-Content -LiteralPath $results -Raw
if($report.'test-run'.result -ne 'Passed'){throw "Tests failed: $results"}
$smokeOutput=Join-Path $taskRoot 'output/Skills/Runtime'
RunUnity @('-executeMethod','Kocp.Skills.Editor.SkillRuntimeSmoke.Begin','-skillOutput',('"'+$smokeOutput+'"')) (Join-Path $taskLogs 'Play.log')
if(-not (Select-String -LiteralPath (Join-Path $taskLogs 'Play.log') -SimpleMatch 'SKILL_PLAY_SMOKE_OK' -Quiet)){throw 'Missing Play mode verification marker'}
$after=Snapshot
if($before.Count -ne $after.Count){throw 'Source set changed during build'}
foreach($p in $before.Keys){if($before[$p] -ne $after[$p]){throw "Concurrent source edit: $p"}}
if($CopyBack){
    Copy-Item -LiteralPath "$taskStage/Assets/Game/Skills" -Destination "$taskRoot/Assets/Game" -Recurse -Force
    Copy-Item -LiteralPath "$taskStage/Assets/Game/Skills.meta" -Destination "$taskRoot/Assets/Game/Skills.meta" -Force
    foreach($relative in @('Assets/Code/Skills','Assets/Editor/Skills')){
        $source=Join-Path $taskStage $relative
        Get-ChildItem -LiteralPath $source -Filter '*.meta' -Recurse -File | ForEach-Object {
            $destination=Join-Path $taskRoot $_.FullName.Substring($taskStage.Length+1)
            if(-not(Test-Path -LiteralPath $destination)){Copy-Item -LiteralPath $_.FullName -Destination $destination}
        }
        if(-not(Test-Path -LiteralPath "$taskRoot/$relative.meta")){Copy-Item -LiteralPath "$source.meta" -Destination "$taskRoot/$relative.meta"}
    }
}
Write-Output "PASS: $($report.'test-run'.passed) tests; skill training scene; copied=$CopyBack"
