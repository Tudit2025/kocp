param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/Appearance03Bake',
    [switch]$CopyBack,
    [switch]$SkipTests,
    [switch]$CaptureRuntimePreview
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage
New-Item -ItemType Directory -Force -Path "$taskRoot/Logs" | Out-Null
$taskLog = "$taskRoot/Logs/Appearance03Build.log"
$taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-executeMethod','Kocp.Appearance.Editor.Prototype03AppearanceBuilder.BuildBatch','-logFile',('"'+$taskLog+'"'))
$taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
if ($taskProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $taskLog -SimpleMatch 'APPEARANCE03_OK' -Quiet)) { throw "Appearance03 build failed: $taskLog" }
if (-not $SkipTests) {
    $taskResults = "$taskRoot/Tools/Appearance03/TestResults.xml"
    $taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-runTests','-testPlatform','EditMode','-assemblyNames','Kocp.Appearance.Tests','-testResults',('"'+$taskResults+'"'),'-logFile',('"'+$taskRoot+'/Logs/Appearance03Tests.log"'))
    $taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
    if ($taskProcess.ExitCode -ne 0) { throw 'Appearance03 tests failed.' }
    [xml]$taskXml = Get-Content -LiteralPath $taskResults
    if ($taskXml.'test-run'.result -ne 'Passed') { throw 'Appearance03 test assertions failed.' }
}
if ($CaptureRuntimePreview) {
    $taskPreviewLog = "$taskRoot/Logs/Appearance03Runtime.log"
    $taskArgs = @('-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-executeMethod','Kocp.Appearance.Editor.Prototype03WardrobeCapture.Start','-logFile',('"'+$taskPreviewLog+'"'))
    $taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
    if ($taskProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $taskPreviewLog -SimpleMatch 'APPEARANCE03_RUNTIME_OK' -Quiet)) { throw 'Appearance03 runtime preview failed.' }
}
if ($CopyBack) {
    # Publish the current wardrobe assets and its single canonical scene.
    foreach ($relative in @('Assets/Art/Characters/Appearance03','Assets/Game/Appearance03','Assets/Scenes/AppearanceWardrobe.unity')) {
        $source = Join-Path $taskStage $relative
        $target = Join-Path $taskRoot $relative
        foreach ($file in Get-ChildItem -LiteralPath $source -Recurse -File -Filter '*.meta') {
            $destination = Join-Path $target $file.FullName.Substring($source.Length + 1)
            if (Test-Path -LiteralPath $destination) {
                $oldGuid = (Select-String -LiteralPath $destination -Pattern '^guid: ').Line
                $newGuid = (Select-String -LiteralPath $file.FullName -Pattern '^guid: ').Line
                if ($oldGuid -ne $newGuid) { throw "GUID mismatch: $destination" }
            }
        }
        if (Test-Path -LiteralPath "$target.meta") {
            if ((Select-String -LiteralPath "$source.meta" -Pattern '^guid: ').Line -ne (Select-String -LiteralPath "$target.meta" -Pattern '^guid: ').Line) { throw "GUID mismatch: $target.meta" }
        }
    }
    foreach ($relative in @('Assets/Art/Characters/Appearance03','Assets/Game/Appearance03','Assets/Scenes/AppearanceWardrobe.unity')) {
        $source = Join-Path $taskStage $relative; $target = Join-Path $taskRoot $relative
        if (Test-Path -LiteralPath $source -PathType Container) {
            New-Item -ItemType Directory -Force -Path $target | Out-Null
            & robocopy $source $target /E /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
            if ($LASTEXITCODE -ge 8) { throw "Could not publish $relative" }
        } else { Copy-Item -LiteralPath $source -Destination $target -Force }
        if (-not (Test-Path -LiteralPath "$target.meta")) { Copy-Item -LiteralPath "$source.meta" -Destination "$target.meta" }
    }
    foreach ($relative in @('Assets/Code/Appearance','Assets/Editor/Appearance')) {
        foreach ($file in Get-ChildItem -LiteralPath (Join-Path $taskStage $relative) -Recurse -File -Filter '*.meta') {
            $destination = Join-Path $taskRoot $file.FullName.Substring($taskStage.Length + 1)
            if (-not (Test-Path -LiteralPath $destination)) { Copy-Item -LiteralPath $file.FullName -Destination $destination }
        }
    }
}
Write-Output "Appearance03 build validated. CopyBack=$CopyBack; TestsSkipped=$SkipTests"
