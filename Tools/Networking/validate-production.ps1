param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/FishNetProduction',
    [string]$BuildLabel = '',
    [string[]]$Scenes = @('Assets/Scenes/CharacterDemo.unity'),
    [switch]$SkipTests,
    [switch]$SkipBuild
)
$ErrorActionPreference = 'Stop'
if ($BuildLabel -and $BuildLabel -notmatch '^[A-Za-z0-9_-]+$') { throw 'Invalid build label.' }
$networkRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$networkStage = [IO.Path]::GetFullPath((Join-Path $networkRoot $Stage))
$networkLogs = Join-Path $networkRoot 'Logs/Networking'
New-Item -ItemType Directory -Force -Path $networkLogs | Out-Null
if (-not $SkipBuild) {
    if (-not $SkipTests) {
        & powershell -ExecutionPolicy Bypass -File (Join-Path $networkRoot 'Tools/Architecture/test.ps1') -Unity $Unity -Stage $Stage
        if ($LASTEXITCODE -ne 0) { throw 'Regression gate failed.' }
    } else {
        . (Join-Path $networkRoot 'Tools/Unity/StageProject.ps1')
        Sync-UnityProjectStage -WorkspaceRoot $networkRoot -StageRoot $networkStage
    }
    $networkBuildLog = Join-Path $networkLogs ('Production-Build-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.log')
    $networkBuildArgs = @('-batchmode','-quit','-projectPath',('"'+$networkStage+'"'),
        '-executeMethod','Kocp.Networking.Editor.NetworkProductionBuilder.Build','-logFile',('"'+$networkBuildLog+'"'))
    if ($BuildLabel) { $networkBuildArgs += @('-kocpBuildLabel', $BuildLabel) }
    $networkBuild = Start-Process -FilePath $Unity -ArgumentList $networkBuildArgs -WindowStyle Hidden -PassThru
    # Wait for this editor, not its shared licensing-service descendants.
    $networkBuild.WaitForExit()
    if ($networkBuild.ExitCode -ne 0) { throw "Production build failed: $networkBuildLog" }
}
$networkExe = Join-Path $networkStage 'output/Networking/Production'
if ($BuildLabel) { $networkExe = Join-Path $networkExe $BuildLabel }
$networkExe = Join-Path $networkExe 'Kocp.exe'
if (-not (Test-Path -LiteralPath $networkExe)) { throw 'No production executable.' }
foreach ($networkScene in $Scenes) {
    foreach ($networkTopology in @('Server','Host')) {
        $networkProcesses = @()
        $networkPort = Get-Random -Minimum 24000 -Maximum 40000
        $networkModes = if ($networkTopology -eq 'Server') { @('Server','Client','Client') } else { @('Host','Client') }
        $networkStamp = Get-Date -Format 'yyyyMMdd-HHmmss'
        try {
            for ($i = 0; $i -lt $networkModes.Count; $i++) {
                $networkLog = Join-Path $networkLogs ("Production-$([IO.Path]::GetFileNameWithoutExtension($networkScene))-$networkTopology-$i-$networkStamp.log")
                $networkArgs = @('-batchmode','-nographics','-kocpProductionSmoke','-kocpMode',$networkModes[$i],
                    '-kocpScene',('"'+$networkScene+'"'),'-kocpPort',$networkPort,'-logFile',('"'+$networkLog+'"'))
                $networkProcess = Start-Process -FilePath $networkExe -ArgumentList $networkArgs -WindowStyle Hidden -PassThru
                $networkProcesses += [PSCustomObject]@{Process=$networkProcess; Log=$networkLog}
                if ($i -eq 0) { Start-Sleep -Seconds 3 }
                if ($i -eq 1 -and $networkModes.Count -eq 3) { Start-Sleep -Seconds 6 }
            }
            foreach ($entry in $networkProcesses) {
                if (-not $entry.Process.WaitForExit(120000)) { throw "Timed out: $($entry.Log)" }
                $entry.Process.Refresh()
                if ($entry.Process.ExitCode -ne 0 -or -not (Select-String -LiteralPath $entry.Log -Pattern 'KOCP_PRODUCTION_SMOKE PASS' -Quiet) -or
                    (Select-String -LiteralPath $entry.Log -Pattern 'Exception:|KOCP_NETWORK_REJECT|error CS[0-9]+' -Quiet)) {
                    throw "Production smoke failed: $($entry.Log)"
                }
                Write-Output (Select-String -LiteralPath $entry.Log -Pattern 'KOCP_PRODUCTION_SMOKE PASS').Line
            }
        } finally {
            foreach ($entry in $networkProcesses) {
                if (-not $entry.Process.HasExited) { $entry.Process.Kill(); $entry.Process.WaitForExit() }
                $entry.Process.Dispose()
            }
        }
    }
}
