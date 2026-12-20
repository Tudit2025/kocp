$ErrorActionPreference = 'Stop'
$projectileRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$projectileStage = Join-Path $projectileRoot 'Temp/ProjectileValidation'
if (-not (Test-Path -LiteralPath (Join-Path $projectileStage 'Assets/Game/Projectiles/Resources/Projectiles/Catalog.asset'))) { throw 'Run build.ps1 first.' }
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $projectileRoot -StageRoot $projectileStage -RelativePaths @('Assets/Editor/Projectiles') -SkipPackageResolution
$env:KOCP_PROJECTILE_CAPTURE = Join-Path $projectileRoot 'Assets/Game/Projectiles/Preview'
$captureLog = Join-Path $projectileRoot 'Logs/Projectiles/GameView.log'
$captureArgs = @('-force-d3d11','-projectPath',('"'+$projectileStage+'"'),'-executeMethod',
    'Kocp.Projectiles.Editor.ProjectileGameViewCapture.Start','-logFile',('"'+$captureLog+'"'))
try {
    $capture = Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe' -ArgumentList $captureArgs -WindowStyle Hidden -PassThru -Wait
    if ($capture.ExitCode -ne 0) { Get-Content -LiteralPath $captureLog -Tail 50; throw 'Projectile Game view capture failed.' }
} finally { Remove-Item Env:KOCP_PROJECTILE_CAPTURE }
Write-Output 'Captured actual projectile warnings and explosions in CharacterDemo.'
