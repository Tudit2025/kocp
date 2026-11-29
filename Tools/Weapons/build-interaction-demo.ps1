param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/WeaponGameBake',
    [switch]$CopyBack,
    [switch]$SkipTests,
    [switch]$SkipRuntimePreview
)
$ErrorActionPreference = 'Stop'
# Legacy command, same unified character demo and validation as the wardrobe build.
& (Join-Path $PSScriptRoot '../Appearance/build.ps1') -Unity $Unity -Stage $Stage -CopyBack:$CopyBack -SkipTests:$SkipTests -CaptureRuntimePreview:(-not $SkipRuntimePreview)
if (-not $SkipTests) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../Appearance/TestResults.xml') -Destination (Join-Path $PSScriptRoot 'InteractionDemoTestResults.xml') -Force
}
