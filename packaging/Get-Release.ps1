param([Parameter(Mandatory)][string]$Tag)
$ErrorActionPreference = 'Stop'
if ($Tag -cnotmatch '^v[0-9]+\.[0-9]+\.[0-9]+$') { throw 'Expected a stable vX.Y.Z tag.' }
$repo = 'rperez93/aurelia'
$release = gh api "repos/$repo/releases/tags/$Tag" | ConvertFrom-Json
if ($LASTEXITCODE -or $release.tag_name -cne $Tag -or $release.draft -or $release.prerelease -or !$release.published_at) {
    throw 'Expected a published, stable Aurelia release.'
}
$asset = @($release.assets | Where-Object { $_.name -ceq 'AureliaSetup.exe' })
if ($asset.Count -ne 1 -or $asset[0].state -ne 'uploaded' -or $asset[0].size -gt 8MB -or
    $asset[0].digest -cnotmatch '^sha256:[0-9a-f]{64}$') { throw 'Missing or invalid setup asset or SHA-256 digest.' }
gh release download $Tag --repo $repo --pattern AureliaSetup.exe
if ($LASTEXITCODE) { throw 'Could not download the release asset.' }
& "$PSScriptRoot/New-Manifest.ps1" -Tag $Tag -Digest $asset[0].digest
