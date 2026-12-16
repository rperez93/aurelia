# Run in Windows PowerShell on disposable GitHub Windows images only.
$ErrorActionPreference = 'Stop'
function Test-ManifestSupport {
    if (!(Get-Command winget.exe -ErrorAction SilentlyContinue)) { return $false }
    $version = winget.exe --version
    Write-Host "WinGet $version"
    return !$LASTEXITCODE -and $version -match '^v(\d+\.\d+\.\d+)' -and [version]$Matches[1] -ge [version]'1.28.0'
}
if (Test-ManifestSupport) { exit 0 }
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') {
    throw 'Install WinGet 1.28 or newer before validating locally.'
}
$base = 'https://github.com/microsoft/winget-cli/releases/download/v1.30.320'
$dir = Join-Path $env:RUNNER_TEMP 'winget-client'
$null = New-Item -ItemType Directory -Force $dir
function Get-VerifiedFile($Name,$Hash) {
    $file = Join-Path $dir $Name
    curl.exe --fail --silent --show-error --location --retry 2 --max-time 90 --output $file "$base/$Name"
    if ($LASTEXITCODE -or (Get-FileHash $file).Hash -ne $Hash) { throw "Failed to verify $Name" }
    return $file
}
$zip = Get-VerifiedFile 'DesktopAppInstaller_Dependencies.zip' '30201a7a84d2204ec2f22729794f86f726cde5c6f33437d1e54a2bc113b500a0'
$bundle = Get-VerifiedFile 'Microsoft.DesktopAppInstaller_8wekyb3d8bbwe.msixbundle' 'b2e5161a4e767b18965712a709ddb1b9c01e277a315deb0e125637fa2e627a3c'
Expand-Archive -Path $zip -DestinationPath $dir -Force
$deps = @(Get-ChildItem "$dir\x64" -File -Recurse | Where-Object { $_.Extension -in '.appx','.msix' } | ForEach-Object FullName)
if (!$deps) { throw 'No x64 dependencies found' }
Add-AppxPackage -Path $bundle -DependencyPath $deps
if (!(Test-ManifestSupport)) { throw 'WinGet 1.28 or newer is required.' }
