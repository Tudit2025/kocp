param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe',
    [ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$ReviewName = 'armed-run-review',
    [switch]$SampleRifleReference
)
$ErrorActionPreference = 'Stop'
$reviewWorkspace = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$reviewStage = Join-Path $reviewWorkspace 'Temp/CombatHudValidation'
$reviewOutput = Join-Path $reviewWorkspace ('output/' + $ReviewName)
New-Item -ItemType Directory -Force -Path $reviewOutput | Out-Null
$reviewActive = Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object { $_.CommandLine -like ('*' + $reviewStage.Replace('/', '\') + '*') }
if ($reviewActive) { throw 'The isolated review project is already in use. Wait for that recording to finish.' }
. (Join-Path $reviewWorkspace 'Tools/Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $reviewWorkspace -StageRoot $reviewStage
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ArmedRunReviewCapture.cs') -Destination (Join-Path $reviewStage 'Assets/Editor/Weapons/ArmedRunReviewCapture.cs') -Force
$reviewMethod = 'Kocp.Weapons.Editor.ArmedRunReviewCapture.Run'
if ($SampleRifleReference) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'RifleRunReferenceCapture.cs') -Destination (Join-Path $reviewStage 'Assets/Editor/Weapons/RifleRunReferenceCapture.cs') -Force
    Copy-Item -LiteralPath (Join-Path $reviewWorkspace 'Docs/Rifle Run.fbx') -Destination (Join-Path $reviewStage 'Assets/Editor/Weapons/Rifle Run.fbx') -Force
    $reviewMethod = 'Kocp.Weapons.Editor.RifleRunReferenceCapture.Run'
}
$env:KOCP_ARMED_RUN_OUTPUT = $reviewOutput
$reviewLog = Join-Path $reviewOutput ('unity-capture-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.log')
$reviewProcess = Start-Process -FilePath $Unity -ArgumentList @('-batchmode','-force-d3d11','-projectPath',('"'+$reviewStage+'"'),'-executeMethod',$reviewMethod,'-logFile',('"'+$reviewLog+'"')) -WindowStyle Hidden -PassThru
Write-Output "Unity recording PID: $($reviewProcess.Id)"
$reviewProcess.WaitForExit()
if ($reviewProcess.ExitCode -ne 0) { Get-Content -LiteralPath $reviewLog -Tail 70; throw 'Recording failed.' }
if (-not (Select-String -LiteralPath $reviewLog -SimpleMatch 'ARMED_RUN_CAPTURE_OK' -Quiet)) { throw 'Recording marker missing.' }
Copy-Item -LiteralPath $reviewLog -Destination (Join-Path $reviewOutput 'unity-capture.log') -Force
Write-Output "Recording complete: $reviewOutput"
