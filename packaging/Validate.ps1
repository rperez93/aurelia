param([Parameter(Mandatory)][string]$Tag)
$ErrorActionPreference = 'Stop'
$path = "out/manifests/r/rperez93/Aurelia/$($Tag.Substring(1))"
winget.exe validate --manifest $path --disable-interactivity
if ($LASTEXITCODE) { throw 'WinGet validation failed.' }
