param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe',
    [switch]$SkipSync,
    [switch]$SkipTests,
    [switch]$Capture
)
$ErrorActionPreference = 'Stop'
$reviewRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
# The live Unity Editor clears its Temp directory; keep this isolated project in Library instead.
$reviewStage = [IO.Path]::GetFullPath((Join-Path $reviewRoot 'Library/HitZoneValidation'))
$reviewPrefix = [IO.Path]::GetFullPath((Join-Path $reviewRoot 'Library')) + '\'
if (-not $reviewStage.StartsWith($reviewPrefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe review stage path.' }
foreach ($reviewPath in @((Join-Path $reviewRoot 'Library'), $reviewStage)) {
    if ((Test-Path -LiteralPath $reviewPath) -and ((Get-Item -LiteralPath $reviewPath -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'Review stage cannot traverse a reparse point.'
    }
}
if (-not $SkipSync) {
    foreach ($reviewFolder in @('Assets','Packages','ProjectSettings')) {
        $reviewSource = Join-Path $reviewRoot $reviewFolder
        $reviewTarget = Join-Path $reviewStage $reviewFolder
        New-Item -ItemType Directory -Force -Path $reviewTarget | Out-Null
        & robocopy $reviewSource $reviewTarget /MIR /XJ /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "Failed to stage $reviewFolder." }
    }
    $reviewManifestPath = Join-Path $reviewStage 'Packages/manifest.json'
    $reviewManifest = Get-Content -LiteralPath $reviewManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach ($dependency in $reviewManifest.dependencies.PSObject.Properties) {
        if ($dependency.Value.StartsWith('file:') -and -not [IO.Path]::IsPathRooted($dependency.Value.Substring(5))) {
            $dependency.Value = 'file:' + [IO.Path]::GetFullPath((Join-Path "$reviewRoot/Packages" $dependency.Value.Substring(5))).Replace('\','/')
        }
    }
    [IO.File]::WriteAllText($reviewManifestPath, ($reviewManifest | ConvertTo-Json -Depth 30))
}
function Invoke-HitZoneEditor([string[]]$ReviewArguments) {
    $process = Start-Process -FilePath $Unity -ArgumentList $ReviewArguments -WindowStyle Hidden -PassThru
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw "Unity review failed, exit $($process.ExitCode)." }
}
if (-not $SkipTests) {
    $results = Join-Path $PSScriptRoot 'TestResults.xml'
    Invoke-HitZoneEditor @('-batchmode','-force-d3d11','-projectPath',('"'+$reviewStage+'"'),'-runTests','-testPlatform','EditMode',
        '-testFilter','Kocp.PlayerVisualHints.Tests.HitZoneDebugOverlayTests;Kocp.WeaponGameplay.Tests.PlayerVisualHintIntegrationTests;Kocp.AI.Tests.ParkPrototype03Tests',
        '-testResults',('"'+$results+'"'),'-logFile',('"'+$reviewRoot+'/Logs/HitZoneTests.log"'))
    [xml]$report = Get-Content -LiteralPath $results
    if ($report.'test-run'.result -ne 'Passed' -or [int]$report.'test-run'.total -lt 6) { throw 'Hit-zone tests failed or were not discovered.' }
    Write-Output ('Tests passed: ' + $report.'test-run'.passed)
}
if ($Capture) {
    $captureLog = Join-Path $reviewRoot 'Logs/HitZoneCapture.log'
    Invoke-HitZoneEditor @('-force-d3d11','-projectPath',('"'+$reviewStage+'"'),'-executeMethod','Kocp.SceneReview.Editor.HitZoneReviewCapture.Start',
        '-logFile',('"'+$captureLog+'"'))
    if (-not (Select-String -LiteralPath $captureLog -SimpleMatch 'HIT_ZONE_REVIEW_OK' -Quiet)) { throw 'Capture did not finish.' }
    foreach ($name in @('Park_Standing.png','Park_Crouched.png','Park_Hidden.png')) {
        Copy-Item -LiteralPath (Join-Path $reviewStage "Tools/HitZones/$name") -Destination (Join-Path $PSScriptRoot $name) -Force
    }
    Write-Output 'Game-view captures complete.'
}
