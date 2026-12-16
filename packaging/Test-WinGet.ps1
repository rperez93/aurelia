# Only for throwaway Windows runners. Never run lifecycle tests on a developer's profile.
$ErrorActionPreference = 'Stop'
$homeDir = Join-Path $env:LOCALAPPDATA 'Aurelia'
$target = Join-Path $homeDir 'Aurelia.scr'
$launcher = Join-Path $homeDir 'Aurelia.exe'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Aurelia.lnk'
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\rperez93.Aurelia'
$desktop = 'HKCU:\Control Panel\Desktop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or
    (Test-Path $key) -or (Test-Path $launcher) -or (Test-Path $target)) { throw 'Expected a clean hosted runner.' }
$exe = (Resolve-Path .\AureliaSetup.exe).Path
$version = [Reflection.AssemblyName]::GetAssemblyName($exe).Version.ToString(3)
winget settings --enable LocalManifestFiles
if ($LASTEXITCODE) { throw 'Could not enable local manifests in the test VM' }
# Use the same WinGet switches and installer hash before the public URL exists.
$path = "out/manifests/r/rperez93/Aurelia/$version"
$serve = New-Item -ItemType Directory (Join-Path $env:RUNNER_TEMP 'test-download')
Copy-Item $exe $serve.FullName
$server = Start-Process python -ArgumentList '-m http.server 8950 --bind 127.0.0.1' -WorkingDirectory $serve.FullName -PassThru
try {
    $local = Join-Path $env:RUNNER_TEMP 'local-manifest'
    Copy-Item $path $local -Recurse
    $installer = Join-Path $local 'rperez93.Aurelia.installer.yaml'
    (Get-Content $installer -Raw) -replace 'https://github.com/.+/AureliaSetup.exe','http://127.0.0.1:8950/AureliaSetup.exe' | Set-Content $installer -Encoding utf8
    Start-Sleep -Seconds 1
    # A new unsigned download can require an interactive Windows reputation prompt.
    # Validate the transfer separately. Only execute the original runner build.
    $downloads = Join-Path $env:RUNNER_TEMP 'winget-download'
    winget download --manifest $local --download-directory $downloads --disable-interactivity --accept-source-agreements --accept-package-agreements
    if ($LASTEXITCODE) { throw 'WinGet download failed' }
    $binary = @(Get-ChildItem $downloads -Filter '*.exe' -Recurse)
    if ($binary.Count -ne 1 -or (Get-FileHash $binary[0].FullName).Hash -ne (Get-FileHash $exe).Hash) {
        throw 'WinGet returned unexpected bytes'
    }
    $silent = (Select-String -Path $installer -Pattern '^  Silent: (.+)$').Matches[0].Groups[1].Value
    if ($silent -cne '/silent') { throw 'Unexpected installer switch.' }
    $p = Start-Process $exe -ArgumentList $silent -PassThru
    if (!$p.WaitForExit(20000) -or $p.ExitCode -or !(Test-Path $launcher)) { throw 'Native silent setup failed' }
    winget list --name Aurelia --exact --disable-interactivity --accept-source-agreements
    if ($LASTEXITCODE) { throw 'WinGet detection failed' }
    winget uninstall --name Aurelia --exact --silent --disable-interactivity --accept-source-agreements
    if ($LASTEXITCODE -or (Test-Path $key) -or (Test-Path $target)) { throw 'WinGet uninstall failed' }
} finally { if (!$server.HasExited) { $server.Kill() } }
