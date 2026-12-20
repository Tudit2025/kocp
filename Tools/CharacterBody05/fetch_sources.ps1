$ErrorActionPreference = 'Stop'
$bodySourceRoot = Join-Path $PSScriptRoot 'Sources/MakeHuman'
$bodyRevision = 'a8bc2d54ff0ac92e78ff71431b1023eda42bf482'
$bodyBase = "https://raw.githubusercontent.com/makehumancommunity/makehuman/$bodyRevision/"
$bodyFiles = @(
    'LICENSE.md', 'LICENSE.ASSETS.md',
    'makehuman/data/3dobjs/base.obj',
    'makehuman/data/targets/macrodetails/caucasian-male-young.target',
    'makehuman/data/targets/macrodetails/universal-male-young-averagemuscle-averageweight.target',
    'makehuman/data/targets/macrodetails/universal-male-young-maxmuscle-averageweight.target',
    'makehuman/data/rigs/default.mhskel',
    'makehuman/data/rigs/default_weights.mhw'
)
New-Item -ItemType Directory -Force -Path $bodySourceRoot | Out-Null
$bodyExpected = @{}
$bodyManifestPath = Join-Path $bodySourceRoot 'manifest.json'
if (Test-Path -LiteralPath $bodyManifestPath) {
    $bodyExistingManifest = Get-Content -LiteralPath $bodyManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($bodyExistingManifest.revision -ne $bodyRevision) { throw 'Source manifest revision differs from the pinned revision.' }
    foreach ($bodyRecord in $bodyExistingManifest.files) { $bodyExpected[$bodyRecord.path] = $bodyRecord.sha256 }
}
$bodyManifest = @()
foreach ($bodyFile in $bodyFiles) {
    $bodyDestination = Join-Path $bodySourceRoot ([IO.Path]::GetFileName($bodyFile))
    if (-not (Test-Path -LiteralPath $bodyDestination)) {
        Invoke-WebRequest -UseBasicParsing -Uri ($bodyBase + $bodyFile) -OutFile $bodyDestination -TimeoutSec 60
    }
    $bodyHash = (Get-FileHash -LiteralPath $bodyDestination -Algorithm SHA256).Hash.ToLowerInvariant()
    $bodyShortName = [IO.Path]::GetFileName($bodyFile)
    if ($bodyExpected.ContainsKey($bodyShortName) -and $bodyExpected[$bodyShortName] -ne $bodyHash) { throw "Pinned source hash mismatch: $bodyShortName" }
    $bodyManifest += [ordered]@{ path = $bodyShortName; source = $bodyBase + $bodyFile; sha256 = $bodyHash }
}
$bodyRecord = [ordered]@{ project = 'MakeHuman Community'; revision = $bodyRevision; assetLicense = 'CC0-1.0'; licensePage = 'https://www.makehumancommunity.org/about/license.html'; usage = 'Asset data only; no MakeHuman program code is used.'; files = $bodyManifest }
[IO.File]::WriteAllText((Join-Path $bodySourceRoot 'manifest.json'), ($bodyRecord | ConvertTo-Json -Depth 6), [Text.UTF8Encoding]::new($false))
$bodyReferenceRoot = Join-Path $PSScriptRoot 'References'
New-Item -ItemType Directory -Force -Path $bodyReferenceRoot | Out-Null
$bodyReferences = @(
    [ordered]@{ name = 'ThunderTierOne_Operator.jpg'; image = 'https://images.steamusercontent.com/ugc/1830147983954528272/BD6882958B465E6457C86D144D2087B4687D7FFD/?ima=fit&imcolor=%23000000&impolicy=Letterbox&imw=1024&letterbox=false'; source = 'https://steamcommunity.com/app/377300'; owner = 'KRAFTON / screenshot contributor'; usage = 'Visual reference only; not a model or texture source.' },
    [ordered]@{ name = 'ThunderTierOne_Customization.jpg'; image = 'https://assetsio.gnwcdn.com/jougdseloc5p5aswl97h.jpg?auto=webp&fit=bounds&format=jpg&height=2048&quality=85&width=2048'; source = 'https://www.eurogamer.de/games/thunder-tier-one'; owner = 'KRAFTON / Eurogamer'; usage = 'Visual reference only; not a model or texture source.' }
)
foreach ($bodyReference in $bodyReferences) {
    $bodyReferenceDestination = Join-Path $bodyReferenceRoot $bodyReference.name
    if (-not (Test-Path -LiteralPath $bodyReferenceDestination)) { Invoke-WebRequest -UseBasicParsing -Uri $bodyReference.image -OutFile $bodyReferenceDestination -TimeoutSec 60 }
}
[IO.File]::WriteAllText((Join-Path $bodyReferenceRoot 'sources.json'), ($bodyReferences | ConvertTo-Json -Depth 4), [Text.UTF8Encoding]::new($false))
Write-Output "Downloaded pinned CC0 body data and two Thunder Tier One visual references."
