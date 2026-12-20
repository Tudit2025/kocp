param([string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe', [switch]$CaptureOnly)
$ErrorActionPreference = 'Stop'
$taskWorkspace = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = Join-Path $taskWorkspace 'Temp/CombatHudValidation'
Push-Location $taskWorkspace
try {
    if ($CaptureOnly) {
        . (Join-Path $taskWorkspace 'Tools/Unity/StageProject.ps1')
        Sync-UnityProjectStage -WorkspaceRoot $taskWorkspace -StageRoot $taskStage
    } else {
        & (Join-Path $taskWorkspace 'Tools/Architecture/test.ps1') -Unity $Unity -Stage 'Temp/CombatHudValidation' `
            -TestFilter 'Kocp.SceneReview.Tests;Kocp.PlayerVisualHints.Tests;Kocp.AI.Tests.ParkPrototype03Tests'
    }
    $env:KOCP_COMBAT_HUD_CAPTURE = Join-Path $PSScriptRoot 'Preview'
    $taskLog = Join-Path $taskWorkspace 'Logs/Architecture/CombatHudCapture.log'
    $taskProcess = Start-Process -FilePath $Unity -ArgumentList @('-force-d3d11','-projectPath',('"'+$taskStage+'"'),
        '-executeMethod','Kocp.SceneReview.Editor.CombatHudReviewCapture.Start','-logFile',('"'+$taskLog+'"')) `
        -WindowStyle Hidden -PassThru -Wait
    if ($taskProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $taskLog -Pattern 'COMBAT_HUD_CAPTURE_OK' -Quiet)) {
        throw "HUD capture failed. See $taskLog"
    }
    Write-Output 'Game-view captures passed.'
} finally {
    Remove-Item Env:KOCP_COMBAT_HUD_CAPTURE -ErrorAction SilentlyContinue
    Pop-Location
}
