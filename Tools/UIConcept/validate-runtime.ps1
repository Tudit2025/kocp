param([switch]$Capture,[string]$TestFilter='Kocp.PlayerVisualHints.Tests;Kocp.SceneReview.Tests.ParkCombatHudTests;Kocp.SceneReview.Tests.ParkMovementTests;Kocp.Skills.Tests;Kocp.Consumables.Tests;Kocp.WeaponGameplay.Tests.PlayerVisualHintIntegrationTests')
$ErrorActionPreference='Stop'
$taskRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskTemp=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')
$taskStage=[IO.Path]::GetFullPath((Join-Path $taskTemp 'KocpHudValidation-20261217'))
if(-not $taskStage.StartsWith($taskTemp+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Invalid isolated stage path'}
if((Test-Path -LiteralPath $taskStage) -and ((Get-Item -LiteralPath $taskStage).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Stage must not be a link'}
New-Item -ItemType Directory -Force $taskStage | Out-Null
foreach($relative in @('Assets','Packages','ProjectSettings'))
{
    $target=[IO.Path]::GetFullPath((Join-Path $taskStage $relative))
    if(-not $target.StartsWith($taskStage+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Stage target escaped'}
    if((Test-Path -LiteralPath $target) -and ((Get-Item -LiteralPath $target).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Stage target must not be a link'}
    robocopy (Join-Path $taskRoot $relative) $target /MIR /XJ /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
    if($LASTEXITCODE -ge 8){throw "Staging failed: $relative"}
}
$manifestPath=Join-Path $taskStage 'Packages/manifest.json'
$manifest=Get-Content $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
foreach($dependency in $manifest.dependencies.PSObject.Properties)
{
    $value=[string]$dependency.Value
    if(-not $value.StartsWith('file:')){continue}
    $local=$value.Substring(5)
    if(-not [IO.Path]::IsPathRooted($local)){$dependency.Value='file:'+([IO.Path]::GetFullPath((Join-Path "$taskRoot/Packages" $local))).Replace('\','/')}
}
[IO.File]::WriteAllText($manifestPath,($manifest|ConvertTo-Json -Depth 50),(New-Object Text.UTF8Encoding($false)))
$logs=Join-Path $taskRoot 'Logs/Architecture'
New-Item -ItemType Directory -Force $logs | Out-Null
$results=Join-Path $logs 'HudRuntimeResults.xml'
$unity='C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe'
$argsList=@('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-runTests','-testPlatform','EditMode','-testFilter',$TestFilter,'-testResults',('"'+$results+'"'),'-logFile',('"'+(Join-Path $logs 'HudRuntimeTests.log')+'"'))
$process=Start-Process -FilePath $unity -ArgumentList $argsList -WindowStyle Hidden -PassThru -Wait
if($process.ExitCode -ne 0 -or -not(Test-Path $results)){throw 'Unity test failed; see Logs/Architecture/HudRuntimeTests.log'}
[xml]$report=Get-Content $results -Raw -Encoding UTF8
if($report.'test-run'.result -ne 'Passed'){$report.SelectNodes('//test-case[@result="Failed"]')|ForEach-Object{Write-Output $_.failure.message.InnerText};throw 'HUD regression failed'}
Write-Output "PASS: $($report.'test-run'.passed) tests"
if($Capture)
{
    $env:KOCP_COMBAT_HUD_CAPTURE=Join-Path $taskRoot 'output/ui-runtime'
    try
    {
        $captureLog=Join-Path $logs 'HudRuntimeCapture.log'
        $process=Start-Process -FilePath $unity -ArgumentList @('-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-executeMethod','Kocp.SceneReview.Editor.CombatHudReviewCapture.Start','-logFile',('"'+$captureLog+'"')) -WindowStyle Hidden -PassThru -Wait
        if($process.ExitCode -ne 0 -or -not(Select-String -Path $captureLog -SimpleMatch 'COMBAT_HUD_CAPTURE_OK' -Quiet)){throw 'HUD capture failed'}
        Write-Output 'Game-view captures passed.'
    }
    finally{Remove-Item Env:KOCP_COMBAT_HUD_CAPTURE -ErrorAction SilentlyContinue}
}
