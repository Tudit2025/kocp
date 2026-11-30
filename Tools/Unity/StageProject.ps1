# Shared by isolated Unity builds and tests. This script never publishes assets.
function Sync-UnityProjectStage {
    param(
        [Parameter(Mandatory=$true)][string]$WorkspaceRoot,
        [Parameter(Mandatory=$true)][string]$StageRoot,
        [string[]]$RelativePaths = @('Assets','Packages','ProjectSettings'),
        [switch]$SkipPackageResolution
    )
    $stageWorkspace = [IO.Path]::GetFullPath($WorkspaceRoot).TrimEnd('\','/')
    $stageDestination = [IO.Path]::GetFullPath($StageRoot).TrimEnd('\','/')
    $stageTempPrefix = [IO.Path]::GetFullPath((Join-Path $stageWorkspace 'Temp')) + [IO.Path]::DirectorySeparatorChar
    if (-not $stageDestination.StartsWith($stageTempPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Stage must be a disposable subdirectory of the workspace Temp directory.'
    }
    # Reject an existing junction in the destination's ancestry before mirroring any files.
    $stageAncestor = $stageDestination
    while ($stageAncestor.Length -gt $stageWorkspace.Length) {
        if ((Test-Path -LiteralPath $stageAncestor) -and
            ((Get-Item -LiteralPath $stageAncestor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Stage cannot traverse a reparse point: $stageAncestor"
        }
        $stageAncestor = Split-Path -Parent $stageAncestor
    }
    foreach ($relative in $RelativePaths) {
        $stageSource = [IO.Path]::GetFullPath((Join-Path $stageWorkspace $relative))
        $stageTarget = [IO.Path]::GetFullPath((Join-Path $stageDestination $relative))
        if (-not $stageSource.StartsWith($stageWorkspace + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or
            -not $stageTarget.StartsWith($stageDestination + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Stage path escapes its project: $relative"
        }
        if (-not (Test-Path -LiteralPath $stageSource)) { throw "Missing staging source: $relative" }
        if (Test-Path -LiteralPath $stageSource -PathType Container) {
            New-Item -ItemType Directory -Force -Path $stageTarget | Out-Null
            # Exact source mirroring removes moved/deleted scripts from old validation projects.
            # Junctions are excluded; the target is a verified disposable stage, never the live Assets folder.
            & robocopy $stageSource $stageTarget /MIR /XJ /NFL /NDL /NJH /NJS /NP /R:1 /W:1 | Out-Null
            if ($LASTEXITCODE -ge 8) { throw "Could not stage $relative." }
        } else {
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $stageTarget) | Out-Null
            Copy-Item -LiteralPath $stageSource -Destination $stageTarget -Force
        }
        if (Test-Path -LiteralPath "$stageSource.meta") { Copy-Item -LiteralPath "$stageSource.meta" -Destination "$stageTarget.meta" -Force }
    }
    if ($SkipPackageResolution) { return }
    $stageManifestPath = Join-Path $stageDestination 'Packages/manifest.json'
    $stageManifest = Get-Content -LiteralPath $stageManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach ($dependency in $stageManifest.dependencies.PSObject.Properties) {
        $value = [string]$dependency.Value
        if (-not $value.StartsWith('file:')) { continue }
        $localPath = $value.Substring(5)
        if ([IO.Path]::IsPathRooted($localPath)) { continue }
        $resolved = [IO.Path]::GetFullPath((Join-Path "$stageWorkspace/Packages" $localPath))
        if (-not (Test-Path -LiteralPath $resolved)) { throw "Missing package: $($dependency.Name)" }
        $dependency.Value = 'file:' + $resolved.Replace('\','/')
    }
    [IO.File]::WriteAllText($stageManifestPath, ($stageManifest | ConvertTo-Json -Depth 50))
}
