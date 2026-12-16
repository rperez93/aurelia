[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Tag,
    [string]$Installer = '.\AureliaSetup.exe',
    [string]$Output = '.\out',
    [string]$Digest
)
$ErrorActionPreference = 'Stop'
if ($Tag -cnotmatch '^v(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$') { throw 'Expected a stable vX.Y.Z tag.' }
$version = $Tag.Substring(1)
if ([version]$version -lt [version]'1.4.0') { throw 'Older releases lack unattended setup.' }
$id = 'rperez93.Aurelia'
$repo = 'https://github.com/rperez93/aurelia'
$file = Get-Item -LiteralPath $Installer
if ($file.Name -cne 'AureliaSetup.exe' -or $file.Length -gt 8MB) { throw 'Invalid installer asset.' }
$hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
if ($Digest -and $Digest -ne "sha256:$hash") { throw 'GitHub asset digest mismatch.' }
$assembly = [Reflection.AssemblyName]::GetAssemblyName($file.FullName)
if ($assembly.Name -cne 'AureliaSetup' -or $assembly.Version.ToString() -ne "$version.0" -or
    $file.VersionInfo.ProductName -cne 'Aurelia') { throw 'Installer identity or version does not match the release.' }
$stream = [IO.BinaryReader]::new([IO.File]::OpenRead($file.FullName))
try {
    $stream.BaseStream.Position = 60
    $stream.BaseStream.Position = $stream.ReadInt32()
    if ($stream.ReadUInt32() -ne 0x4550 -or $stream.ReadUInt16() -ne 0x8664) { throw 'Expected x64 PE.' }
} finally { $stream.Dispose() }
$path = Join-Path $Output "manifests/r/rperez93/Aurelia/$version"
$null = New-Item -ItemType Directory -Force -Path $path
function Write-Manifest([string]$Type, [string]$Suffix, [string]$Body) {
    $yaml = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.$Type.1.10.0.schema.json

PackageIdentifier: $id
PackageVersion: $version
$Body
ManifestType: $Type
ManifestVersion: 1.10.0
"@
    [IO.File]::WriteAllText((Join-Path (Resolve-Path $path).Path "$id$Suffix.yaml"), $yaml.TrimEnd()+"`n", [Text.UTF8Encoding]::new($false))
}
Write-Manifest version '' 'DefaultLocale: en-US'
Write-Manifest installer '.installer' @"
MinimumOSVersion: 10.0.15063.0
InstallerType: exe
Scope: user
InstallModes:
- interactive
- silent
InstallerSwitches:
  Silent: /silent
  SilentWithProgress: /silent
UpgradeBehavior: install
AppsAndFeaturesEntries:
- DisplayName: Aurelia
  Publisher: Rafael P$([char]0xe9)rez
  ProductCode: rperez93.Aurelia
Installers:
- Architecture: x64
  InstallerUrl: $repo/releases/download/$Tag/AureliaSetup.exe
  InstallerSha256: $hash
"@
Write-Manifest defaultLocale '.locale.en-US' @"
PackageLocale: en-US
Publisher: Rafael P$([char]0xe9)rez
PublisherUrl: https://github.com/rperez93
PublisherSupportUrl: $repo/issues
PackageName: Aurelia
PackageUrl: $repo
License: MIT
LicenseUrl: $repo/blob/$Tag/LICENSE
ShortDescription: GPU-accelerated particle screensaver for Windows with multi-monitor support.
Description: Preview light streams and soft particles across your Windows displays. Open Aurelia from Start to choose the motion, colors and haze and enable the screensaver.
Tags:
- direct2d
- multi-monitor
- particles
- screensaver
ReleaseNotesUrl: $repo/releases/tag/$Tag
"@
Write-Host "Prepared $id $version using SHA-256 $hash"
