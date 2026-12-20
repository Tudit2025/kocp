param(
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe',
    [string]$Stage = 'Temp/Appearance03Bake',
    [switch]$CopyBack,
    [switch]$SkipTests,
    [switch]$SkipBuild,
    [switch]$CaptureRuntimePreview
)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskStage = [IO.Path]::GetFullPath((Join-Path $taskRoot $Stage))
. (Join-Path $PSScriptRoot '../Unity/StageProject.ps1')
$taskBaselinePath = Join-Path $taskRoot 'Temp/ClothingSourceHashes.json'
function Merge-ClothingMaterialArrays([string]$Original, [string]$Generated) {
    # Unity may serialize newly introduced gameplay fields when saving a prefab.
    # Publish material arrays and obsolete preview visibility, keyed by stable YAML IDs.
    $taskDocPattern = '(?m)(?=^--- !u!)'
    $taskIdPattern = '^--- !u!\d+ &-?\d+'
    $taskMaterialPattern = '(?m)^  m_Materials:\r?\n(?:  -[^\r\n]*\r?\n)*'
    $taskOverridePattern = '(?m)^    - target:[^\r\n]*\r?\n      propertyPath: ''?m_Materials\.[^\r\n]*\r?\n      value:[^\r\n]*\r?\n      objectReference:[^\r\n]*\r?\n'
    $taskGeneratedDocs = @{}
    foreach ($doc in [regex]::Split($Generated, $taskDocPattern)) {
        $id = [regex]::Match($doc, $taskIdPattern).Value
        if ($id) { $taskGeneratedDocs[$id] = $doc }
    }
    $taskMergedDocs = foreach ($doc in [regex]::Split($Original, $taskDocPattern)) {
        $id = [regex]::Match($doc, $taskIdPattern).Value
        if (-not $id) { $doc; continue }
        if (-not $taskGeneratedDocs.ContainsKey($id)) { throw "Prefab object identity changed: $id" }
        $replacement = [string]$taskGeneratedDocs[$id]
        $blocks = [regex]::Matches($replacement, $taskMaterialPattern)
        if ($blocks.Count -ne [regex]::Matches($doc, $taskMaterialPattern).Count -or $blocks.Count -gt 1) { throw "Renderer layout changed: $id" }
        $merged = $doc
        if ($blocks.Count -eq 1) {
            $materialText = $blocks[0].Value
            $merged = [regex]::Replace($merged, $taskMaterialPattern, [System.Text.RegularExpressions.MatchEvaluator]{ param($m) $materialText })
        }
        $oldOverrides = [regex]::Matches($merged, $taskOverridePattern)
        $newOverrides = [regex]::Matches($replacement, $taskOverridePattern)
        if ($oldOverrides.Count -gt 0) {
            $overrideText = ($newOverrides | ForEach-Object { $_.Value }) -join ''
            $insertAt = $oldOverrides[0].Index
            $merged = [regex]::Replace($merged, $taskOverridePattern, '')
            $merged = $merged.Insert($insertAt, $overrideText)
        } elseif ($newOverrides.Count -gt 0) { throw "New prefab material override layout: $id" }
        if ($id.StartsWith('--- !u!1 ') -and $merged -match '(?m)^  m_Name: (Editor Preview 03|Dressed body)\r?$') {
            $active = [regex]::Match($replacement, '(?m)^  m_IsActive: [01]').Value
            if ($active) { $merged = [regex]::Replace($merged, '(?m)^  m_IsActive: [01]', $active) }
        }
        $merged
    }
    return $taskMergedDocs -join ''
}
if (-not $SkipBuild) {
    # Detect edits made by the user while the isolated Editor is building.
    $taskHashes = @{}
    foreach ($file in Get-ChildItem -LiteralPath "$taskRoot/Assets" -Recurse -File) {
        $taskHashes[$file.FullName.Substring($taskRoot.Length + 1).Replace('\','/')] = (Get-FileHash -LiteralPath $file.FullName).Hash
    }
    $taskHashes | ConvertTo-Json | Set-Content -LiteralPath $taskBaselinePath -Encoding UTF8
    Sync-UnityProjectStage -WorkspaceRoot $taskRoot -StageRoot $taskStage
    New-Item -ItemType Directory -Force -Path "$taskRoot/Logs" | Out-Null
    $taskLog = "$taskRoot/Logs/ClothingMaterialsBuild.log"
    $taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-executeMethod','Kocp.Appearance.Editor.ClothingMaterialBuilder.BuildBatch','-pixelMaterialSourceRoot',('"'+$PSScriptRoot+'"'),'-logFile',('"'+$taskLog+'"'))
    $taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
    if ($taskProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $taskLog -SimpleMatch 'CLOTHING_MATERIALS_OK' -Quiet)) { throw "Clothing build failed: $taskLog" }
}
if (-not $SkipTests) {
    $taskResults = "$taskRoot/Tools/PixelMaterials/ClothingTestResults.xml"
    $taskArgs = @('-batchmode','-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-runTests','-testPlatform','EditMode','-testFilter','Kocp.Appearance.Tests;Kocp.AI.Tests.ParkPrototype03Tests','-testResults',('"'+$taskResults+'"'),'-logFile',('"'+$taskRoot+'/Logs/ClothingMaterialsTests.log"'))
    $taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
    [xml]$taskXml = Get-Content -LiteralPath $taskResults
    if ($taskProcess.ExitCode -ne 0 -or $taskXml.'test-run'.result -ne 'Passed') { throw 'Clothing material tests failed.' }
}
if ($CaptureRuntimePreview) {
    foreach ($capture in @(
        @{ Method = 'Kocp.Appearance.Editor.Prototype03WardrobeCapture.Start'; Log = 'ClothingWardrobeRuntime'; Marker = 'APPEARANCE03_RUNTIME_OK' },
        @{ Method = 'Kocp.SceneReview.Editor.ParkPrototype03Capture.Start'; Log = 'ClothingParkRuntime'; Marker = 'PARK_PROTOTYPE03_RUNTIME_OK' }
    )) {
        $taskLog = "$taskRoot/Logs/$($capture.Log).log"
        $taskArgs = @('-force-d3d11','-projectPath',('"'+$taskStage+'"'),'-executeMethod',$capture.Method,'-logFile',('"'+$taskLog+'"'))
        $taskProcess = Start-Process -FilePath $Unity -ArgumentList $taskArgs -WindowStyle Hidden -PassThru -Wait
        if ($taskProcess.ExitCode -ne 0 -or -not (Select-String -LiteralPath $taskLog -SimpleMatch $capture.Marker -Quiet)) { throw "Runtime capture failed: $taskLog" }
    }
}
if ($CopyBack) {
    $taskBaseline = Get-Content -LiteralPath $taskBaselinePath -Raw | ConvertFrom-Json
    $taskReport = Get-Content -LiteralPath "$taskStage/Library/ClothingPublish.json" -Raw | ConvertFrom-Json
    $taskPaths = @($taskReport.publishPaths)
    foreach ($name in @('Park03_Runtime.png','Park03_Character.png')) {
        $taskPaths += "Assets/Game/ParkPrototype03/Preview/$name", "Assets/Game/ParkPrototype03/Preview/$name.meta"
    }
    foreach ($relative in @('Assets/Editor/Appearance','Assets/Code/Appearance/Tests/Editor')) {
        $taskPaths += Get-ChildItem -LiteralPath (Join-Path $taskStage $relative) -Filter '*.meta' -File | ForEach-Object { $_.FullName.Substring($taskStage.Length + 1).Replace('\','/') }
    }
    $taskCopy = @()
    foreach ($relative in $taskPaths | Sort-Object -Unique) {
        $source = [IO.Path]::GetFullPath((Join-Path $taskStage $relative))
        $target = [IO.Path]::GetFullPath((Join-Path $taskRoot $relative))
        if (-not $source.StartsWith($taskStage + '\', [StringComparison]::OrdinalIgnoreCase) -or -not $target.StartsWith($taskRoot + '\Assets\', [StringComparison]::OrdinalIgnoreCase)) { throw "Unsafe publish path: $relative" }
        if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { throw "Missing generated asset: $relative" }
        $taskNewHash = (Get-FileHash -LiteralPath $source).Hash
        if (Test-Path -LiteralPath $target) {
            $taskOldHash = (Get-FileHash -LiteralPath $target).Hash
            if ($taskOldHash -eq $taskNewHash) { continue }
            if ($taskBaseline.$relative -ne $taskOldHash) { throw "Source changed during build: $relative" }
            if ($relative.EndsWith('.meta') -and (Select-String -LiteralPath $source -Pattern '^guid: ').Line -ne (Select-String -LiteralPath $target -Pattern '^guid: ').Line) { throw "GUID changed: $relative" }
        } elseif ($taskBaseline.$relative) { throw "Source removed during build: $relative" }
        $taskContent = $null
        if (($relative.EndsWith('.prefab') -or $relative -in @('Assets/Scenes/CharacterDemo.unity','Assets/Scenes/ParkPrototype03.unity')) -and (Test-Path -LiteralPath $target)) {
            $taskContent = Merge-ClothingMaterialArrays ([IO.File]::ReadAllText($target)) ([IO.File]::ReadAllText($source))
        }
        $taskCopy += @{ Source = $source; Target = $target; Content = $taskContent }
    }
    foreach ($file in $taskCopy) {
        New-Item -ItemType Directory -Force -Path (Split-Path $file.Target) | Out-Null
        if (Test-Path -LiteralPath $file.Target) {
            $taskBackup = Join-Path "$taskRoot/Temp/ClothingPublishBefore" $file.Target.Substring($taskRoot.Length + 1)
            New-Item -ItemType Directory -Force -Path (Split-Path $taskBackup) | Out-Null
            Copy-Item -LiteralPath $file.Target -Destination $taskBackup -Force
        }
        if ($null -ne $file.Content) { [IO.File]::WriteAllText($file.Target, $file.Content, [Text.UTF8Encoding]::new($false)) }
        else { Copy-Item -LiteralPath $file.Source -Destination $file.Target -Force }
    }
    Write-Output "Published $($taskCopy.Count) changed files; refreshed $($taskReport.prefabs) prefabs and $($taskReport.sceneCharacters) scene characters."
}
Write-Output 'Clothing material build completed.'
