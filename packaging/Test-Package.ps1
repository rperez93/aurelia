# Only for throwaway Windows runners. Never run lifecycle tests on a developer's profile.
$ErrorActionPreference = 'Stop'
$homeDir = Join-Path $env:LOCALAPPDATA 'Aurelia'
$target = Join-Path $homeDir 'Aurelia.scr'
$launcher = Join-Path $homeDir 'Aurelia.exe'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Aurelia.lnk'
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\rperez93.Aurelia'
$desktop = 'HKCU:\Control Panel\Desktop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or
    (Test-Path $homeDir) -or (Test-Path $key) -or (Test-Path $shortcut)) { throw 'Expected an empty hosted runner profile.' }

function Invoke-Setup($Exe, $Arguments, $Expected=0) {
    $p = Start-Process -FilePath $Exe -ArgumentList $Arguments -PassThru
    if (!$p.WaitForExit(20000)) { $p.Kill(); throw "Setup displayed UI or hung with $Arguments" }
    if ($p.ExitCode -ne $Expected) { throw "Exit $($p.ExitCode) instead of $Expected with $Arguments" }
}
function Get-DesktopState {
    Get-ItemProperty $desktop | Select-Object ScreenSaveActive,ScreenSaveTimeOut,ScreenSaverIsSecure,'SCRNSAVE.EXE' | ConvertTo-Json
}
$before = Get-DesktopState
$exe = (Resolve-Path .\AureliaSetup.exe).Path
$version = [Reflection.AssemblyName]::GetAssemblyName($exe).Version.ToString(3)
$tag = "v$version"
$test = Join-Path $env:RUNNER_TEMP 'old version'
$null = New-Item -ItemType Directory -Path $test
Copy-Item src,assets,Build.cmd $test -Recurse
$code = Join-Path $test 'src\Aurelia.cs'
(Get-Content $code -Raw).Replace("AssemblyVersion(`"$version.0`")",'AssemblyVersion("1.3.99.0")') | Set-Content $code -Encoding utf8
& "$test\Build.cmd"
if ($LASTEXITCODE) { throw 'Test build failed' }
$old = Join-Path $test 'AureliaSetup.exe'

Invoke-Setup $exe /unknown 87
Invoke-Setup $exe '/silent /unknown' 87
Invoke-Setup $old /silent
if ((Get-ItemProperty $key).DisplayVersion -ne '1.3.99') { throw 'First registration failed' }
$settings = Join-Path $homeDir 'appearance.txt'
Set-Content $settings -Value '264BEFF-13' -NoNewline
Invoke-Setup $exe /silent
Invoke-Setup $exe /silent
Invoke-Setup $old /silent 1603
$entry = Get-ItemProperty $key
if ($entry.DisplayVersion -ne $version -or $entry.DisplayName -ne 'Aurelia' -or
    $entry.QuietUninstallString -ne "`"$launcher`" /uninstall /silent" -or
    !(Test-Path $shortcut) -or (Get-Content $settings -Raw) -ne '264BEFF-13' -or
    (Get-FileHash $target).Hash -ne (Get-FileHash $exe).Hash -or
    (Get-FileHash $launcher).Hash -ne (Get-FileHash $exe).Hash -or
    (Get-DesktopState) -ne $before) { throw 'Upgrade, registration or settings failed' }
Invoke-Setup $launcher '/uninstall /silent'
if ((Test-Path $key) -or (Test-Path $launcher) -or (Test-Path $target) -or (Test-Path $shortcut) -or
    (Get-DesktopState) -ne $before -or (Get-Content $settings -Raw) -ne '264BEFF-13') { throw 'Quiet uninstall failed' }
Set-Content $target -Value 'foreign file'
Invoke-Setup $exe /silent 1603
if ((Get-Content $target -Raw).Trim() -ne 'foreign file') { throw 'Foreign file overwritten' }
Remove-Item $target
Write-Host 'Unattended lifecycle and upgrade checks passed'

winget settings --enable LocalManifestFiles
if ($LASTEXITCODE) { throw 'Could not enable local manifests in the test VM' }
# Use the same WinGet switches and installer hash before the public URL exists.
$path = "out/manifests/r/rperez93/Aurelia/$version"
$server = Start-Process python -ArgumentList '-m http.server 8950 --bind 127.0.0.1' -PassThru
try {
    $local = Join-Path $env:RUNNER_TEMP 'local-manifest'
    Copy-Item $path $local -Recurse
    $installer = Join-Path $local 'rperez93.Aurelia.installer.yaml'
    (Get-Content $installer -Raw) -replace 'https://github.com/.+/AureliaSetup.exe','http://127.0.0.1:8950/AureliaSetup.exe' | Set-Content $installer -Encoding utf8
    winget install --manifest $local --silent --disable-interactivity --accept-source-agreements --accept-package-agreements
    if ($LASTEXITCODE -or !(Test-Path $launcher)) { throw 'WinGet install failed' }
    winget list --name Aurelia --exact --disable-interactivity --accept-source-agreements
    if ($LASTEXITCODE) { throw 'WinGet detection failed' }
    winget uninstall --name Aurelia --exact --silent --disable-interactivity
    if ($LASTEXITCODE -or (Test-Path $key) -or (Test-Path $target)) { throw 'WinGet uninstall failed' }
} finally { if (!$server.HasExited) { $server.Kill() } }
