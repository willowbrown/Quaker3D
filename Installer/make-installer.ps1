# Builds Quaker3D-Setup.zip: runs Inno Setup (Quaker3D.iss) to make Quaker3D-Setup.exe, then zips that exe.
param([string]$Out = (Join-Path $env:TEMP 'q3dzip\Quaker3D-Setup.zip'))
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 (ISCC.exe) not found. Install it from https://jrsoftware.org/isdl.php' }
$exeDir = Join-Path $env:TEMP 'q3d_iss'
if (Test-Path $exeDir) { Remove-Item (Join-Path $exeDir 'Quaker3D-Setup.exe') -ErrorAction SilentlyContinue }
& $iscc /Q (Join-Path $PSScriptRoot 'Quaker3D.iss')
if ($LASTEXITCODE -ne 0) { throw "ISCC failed ($LASTEXITCODE)" }
$exe = Join-Path $exeDir 'Quaker3D-Setup.exe'
New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null
if (Test-Path $Out) { Remove-Item $Out }
Compress-Archive -Path $exe -DestinationPath $Out
Write-Host "Wrote $Out"
