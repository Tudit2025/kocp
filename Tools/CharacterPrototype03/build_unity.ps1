param(
    [string]$UnityExecutable = 'C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe',
    [switch]$Capture
)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot '..\CharacterPrototype\build_unity.ps1') -UnityExecutable $UnityExecutable -SourceDirectory $PSScriptRoot
if (-not $Capture) { return }
$buildProject = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../Temp/CharacterAuthoring')).Path
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'UnityReview.cs') -Destination (Join-Path $buildProject 'Assets\Editor\Prototype03Review.cs') -Force
$previewPath = Join-Path $PSScriptRoot 'Preview'
$logPath = Join-Path $PSScriptRoot '.build\unity-render.log'
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $logPath) | Out-Null
$unityArgs = @('-batchmode','-projectPath',('"' + $buildProject + '"'),'-executeMethod','Prototype03Review.BuildBatch',
    '-prototype03ReviewOutput',('"' + $previewPath + '"'),'-logFile',('"' + $logPath + '"'))
$process = Start-Process -FilePath $UnityExecutable -ArgumentList $unityArgs -WindowStyle Hidden -PassThru
$process.WaitForExit()
if ($process.ExitCode -ne 0) {
    Get-Content -LiteralPath $logPath -Tail 60
    throw "Unity render review failed: $($process.ExitCode)"
}
Get-Content -LiteralPath (Join-Path $previewPath 'UnityRenderValidation.json')
