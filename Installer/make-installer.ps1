# Builds Quaker3D-Setup.zip: the installer scripts plus the Windows build in a "game" folder.
param([string]$Out = (Join-Path $env:TEMP 'q3dzip\Quaker3D-Setup.zip'))
$root = Split-Path $PSScriptRoot
$stage = Join-Path $env:TEMP 'q3d_setup_stage\Quaker3D-Setup'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force "$stage\game" | Out-Null
Copy-Item "$root\Builds\Windows\*" "$stage\game" -Recurse
foreach ($f in 'Install.bat', 'Install.ps1', 'Uninstall.ps1', 'README.txt') { Copy-Item (Join-Path $PSScriptRoot $f) $stage }
New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null
if (Test-Path $Out) { Remove-Item $Out }
Compress-Archive -Path $stage -DestinationPath $Out
Write-Host "Wrote $Out"
