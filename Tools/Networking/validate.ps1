param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/FishNetValidation',
    [switch]$SkipTests
)
$ErrorActionPreference = 'Stop'
$networkRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$networkStage = [IO.Path]::GetFullPath((Join-Path $networkRoot $Stage))
$networkLogs = Join-Path $networkRoot 'Logs/Networking'
New-Item -ItemType Directory -Force -Path $networkLogs | Out-Null
if (-not $SkipTests) {
    & powershell -ExecutionPolicy Bypass -File (Join-Path $networkRoot 'Tools/Architecture/test.ps1') -Unity $Unity -Stage $Stage
    if ($LASTEXITCODE -ne 0) { throw 'Unity regression tests failed.' }
} else {
    . (Join-Path $networkRoot 'Tools/Unity/StageProject.ps1')
    Sync-UnityProjectStage -WorkspaceRoot $networkRoot -StageRoot $networkStage
}
$networkStamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$networkBuildLog = Join-Path $networkLogs "Build-$networkStamp.log"
$networkBuildArgs = @('-batchmode','-quit','-projectPath',('"'+$networkStage+'"'),
    '-executeMethod','Kocp.Networking.Editor.NetworkSmokeBuilder.Build','-logFile',('"'+$networkBuildLog+'"'))
$networkBuild = Start-Process -FilePath $Unity -ArgumentList $networkBuildArgs -WindowStyle Hidden -PassThru -Wait
if ($networkBuild.ExitCode -ne 0) { throw "Smoke build failed; inspect $networkBuildLog" }
$networkExe = Join-Path $networkStage 'output/Networking/Client/Movement.exe'
if (-not (Test-Path -LiteralPath $networkExe)) { throw 'Smoke executable was not produced.' }
foreach ($topology in @('Server','Host')) {
    $networkProcesses = @()
    $networkPort = Get-Random -Minimum 24000 -Maximum 40000
    $networkModes = if ($topology -eq 'Server') { @('Server','Client','Client') } else { @('Host','Client') }
    try {
        for ($i = 0; $i -lt $networkModes.Count; $i++) {
            $networkLog = Join-Path $networkLogs "$topology-$i-$networkStamp.log"
            $networkArgs = @('-batchmode','-nographics','-kocpSmoke','-kocpMode',$networkModes[$i],
                '-kocpPort',$networkPort,'-logFile',('"'+$networkLog+'"'))
            $networkProcess = Start-Process -FilePath $networkExe -ArgumentList $networkArgs -WindowStyle Hidden -PassThru
            $networkProcesses += [PSCustomObject]@{ Process = $networkProcess; Log = $networkLog }
            if ($i -eq 0) { Start-Sleep -Seconds 2 }
        }
        foreach ($entry in $networkProcesses) {
            if (-not $entry.Process.WaitForExit(45000)) { throw "Smoke process timed out: $($entry.Log)" }
            $entry.Process.Refresh()
            if ($entry.Process.ExitCode -ne 0 -or -not (Select-String -LiteralPath $entry.Log -Pattern 'KOCP_NETWORK_SMOKE PASS' -Quiet)) {
                throw "Network smoke failed: $($entry.Log)"
            }
            Write-Output (Select-String -LiteralPath $entry.Log -Pattern 'KOCP_NETWORK_SMOKE PASS').Line
        }
    } finally {
        foreach ($entry in $networkProcesses) {
            if (-not $entry.Process.HasExited) { $entry.Process.Kill(); $entry.Process.WaitForExit() }
            $entry.Process.Dispose()
        }
    }
}
Write-Output "PASS: locomotion Server + 2 clients and Host + client. Logs: $networkLogs"
