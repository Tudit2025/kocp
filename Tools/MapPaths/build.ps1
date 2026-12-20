param(
    [ValidateSet('Build','Test','Capture','Publish')][string]$Phase = 'Build',
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe'
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = Join-Path $taskRoot 'Temp/MapPathsValidation'
$taskLogs = Join-Path $taskRoot 'Logs/MapPaths'
$taskReceipt = Join-Path $taskRoot 'Temp/MapPathsSourceHashes.json'
New-Item -ItemType Directory -Force -Path $taskLogs | Out-Null
$protected = @('Assets/Code/MapPaths','Assets/Editor/MapPaths','Assets/Editor/MapProps/MapSurfaceLibrary.cs','Tools/MapPaths/catalog.json','Assets/Art/MapPaths','Assets/Art/MapSurfaces','Assets/Art/PixelMaterials','Assets/Scenes/MapPathWalls.unity','Assets/Scenes/MapPathWalls.unity.meta','Assets/Scenes/MapPathWallCatalog.unity','Assets/Scenes/MapPathWallCatalog.unity.meta')
function Get-Snapshot {
    $result = @{}
    foreach ($relative in $protected) {
        $path = Join-Path $taskRoot $relative
        if (Test-Path -LiteralPath $path) {
            foreach ($file in Get-ChildItem -LiteralPath $path -File -Recurse) {
                $key = $file.FullName.Substring($taskRoot.Length + 1).Replace('\','/')
                $result[$key] = (Get-FileHash -LiteralPath $file.FullName).Hash
            }
        }
        if (Test-Path -LiteralPath "$path.meta") { $result["$relative.meta"] = (Get-FileHash -LiteralPath "$path.meta").Hash }
    }
    return $result
}
function Invoke-Unity([string[]]$Extra, [string]$Log) {
    $arguments = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-logFile',('"'+(Join-Path $taskLogs $Log)+'"')) + $Extra
    $process = Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    if ($process.ExitCode -ne 0) { Get-Content -LiteralPath (Join-Path $taskLogs $Log) -Tail 60; throw "Unity failed: $Log" }
}
if ($Phase -eq 'Build') {
    if (Test-Path -LiteralPath "$taskLogs/Tests.xml") { Remove-Item -LiteralPath "$taskLogs/Tests.xml" }
    New-Item -ItemType Directory -Force -Path $taskStage | Out-Null
    Get-Snapshot | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $taskReceipt -Encoding UTF8
    . (Join-Path $taskRoot 'Tools/Unity/StageProject.ps1')
    $paths = @('Assets/Code/MapPaths','Assets/Editor/MapPaths','Assets/Editor/MapProps/MapSurfaceLibrary.cs','Tools/MapPaths/catalog.json','Assets/Art/MapSurfaces','Assets/Art/PixelMaterials','ProjectSettings/ProjectVersion.txt')
    if (Test-Path -LiteralPath (Join-Path $taskRoot 'Assets/Art/MapPaths')) { $paths += 'Assets/Art/MapPaths' }
    Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage -RelativePaths $paths -SkipPackageResolution
    New-Item -ItemType Directory -Force -Path "$taskStage/Packages" | Out-Null
    $packagePath = [IO.Path]::GetFullPath((Join-Path $taskRoot '../msfr/unity/com.msfr.core')).Replace('\','/')
    $manifest = @{dependencies=@{
        'com.unity.render-pipelines.universal'='17.3.0'; 'com.unity.test-framework'='1.6.0';
        'com.unity.modules.physics'='1.0.0'; 'com.unity.modules.jsonserialize'='1.0.0';
        'com.unity.modules.imageconversion'='1.0.0'; 'com.unity.modules.imgui'='1.0.0';
        'com.unity.modules.terrain'='1.0.0'; 'com.unity.modules.terrainphysics'='1.0.0';
        'com.msfr.core'="file:$packagePath"
    }}
    [IO.File]::WriteAllText("$taskStage/Packages/manifest.json", ($manifest | ConvertTo-Json -Depth 5))
    Invoke-Unity @('-quit','-executeMethod','Kocp.MapPaths.Build.PathWallBuildEntry.Build','-mapPathSources',('"'+(Join-Path $taskRoot 'Tools/PixelMaterials')+'"')) 'Build.log'
    if (-not (Select-String -LiteralPath "$taskLogs/Build.log" -SimpleMatch 'MAP_PATH_WALLS_OK' -Quiet)) { throw 'Missing build completion marker.' }
}
if ($Phase -eq 'Test') {
    $results = Join-Path $taskLogs 'Tests.xml'
    if (Test-Path -LiteralPath $results) { Remove-Item -LiteralPath $results }
    Invoke-Unity @('-runTests','-testPlatform','EditMode','-testFilter','Kocp.MapPaths.Tests','-testResults',('"'+$results+'"')) 'Tests.log'
    [xml]$report = Get-Content -Raw -LiteralPath $results
    if ($report.'test-run'.result -ne 'Passed') { throw "Tests failed: $results" }
    Write-Output "PASS: $($report.'test-run'.passed) tests"
}
if ($Phase -eq 'Capture') { Invoke-Unity @('-quit','-executeMethod','Kocp.MapPaths.Editor.PathWallBatch.CaptureAll') 'Capture.log' }
if ($Phase -eq 'Publish') {
    [xml]$report = Get-Content -Raw -LiteralPath "$taskLogs/Tests.xml"
    if ($report.'test-run'.result -ne 'Passed') { throw 'Passing tests are required before copy-back.' }
    $before = Get-Content -Raw -LiteralPath $taskReceipt | ConvertFrom-Json
    $after = Get-Snapshot
    if (@($before.PSObject.Properties).Count -ne $after.Count) { throw 'Source file set changed during validation.' }
    foreach ($item in $before.PSObject.Properties) { if ($after[$item.Name] -ne $item.Value) { throw "Source changed: $($item.Name)" } }
    foreach ($relative in @('Assets/Code/MapPaths','Assets/Editor/MapPaths','Assets/Art/MapPaths','Assets/Art/MapSurfaces')) {
        $source = Join-Path $taskStage $relative; $destination = Join-Path $taskRoot $relative
        foreach ($file in Get-ChildItem -LiteralPath $source -File -Recurse) {
            $target = Join-Path $destination $file.FullName.Substring($source.Length + 1)
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
            Copy-Item -LiteralPath $file.FullName -Destination $target -Force
        }
        if (-not (Test-Path -LiteralPath "$destination.meta")) { Copy-Item -LiteralPath "$source.meta" -Destination "$destination.meta" }
    }
    foreach ($relative in @('Assets/Scenes/MapPathWalls.unity','Assets/Scenes/MapPathWalls.unity.meta','Assets/Scenes/MapPathWallCatalog.unity','Assets/Scenes/MapPathWallCatalog.unity.meta')) {
        Copy-Item -LiteralPath (Join-Path $taskStage $relative) -Destination (Join-Path $taskRoot $relative)
    }
    Write-Output 'Published two wall families and gallery; existing PixelMaterials and scene settings were not copied.'
}
