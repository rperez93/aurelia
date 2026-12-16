param([Parameter(Mandatory)][string]$Tag)
$ErrorActionPreference = 'Stop'
if (!(Get-Command winget.exe -ErrorAction SilentlyContinue)) {
    if ($env:GITHUB_ACTIONS -ne 'true') { throw 'Install Microsoft App Installer before validating locally.' }
    # Provision WinGet only on disposable Windows runners missing App Installer.
    Install-Module Microsoft.WinGet.Client -Scope CurrentUser -Repository PSGallery -Force
    Import-Module Microsoft.WinGet.Client
    Repair-WinGetPackageManager -Latest -Force
}
$path = "out/manifests/r/rperez93/Aurelia/$($Tag.Substring(1))"
winget.exe validate --manifest $path --disable-interactivity
if ($LASTEXITCODE) { throw 'WinGet validation failed.' }
