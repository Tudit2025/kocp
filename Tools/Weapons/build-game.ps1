param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/WeaponGameBake',
    [switch]$CopyBack,
    [switch]$SkipTests
)
$ErrorActionPreference = 'Stop'
# One pipeline owns character rendering, dressed actors and the demo scene.
& (Join-Path $PSScriptRoot '../Appearance/build.ps1') -Unity $Unity -Stage $Stage -RebuildWeapons -CopyBack:$CopyBack -SkipTests:$SkipTests
if (-not $SkipTests) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../Appearance/TestResults.xml') -Destination (Join-Path $PSScriptRoot 'GameTestResults.xml') -Force
}
