# Quaker 3D installer. Copies the game to your user folder (no administrator rights needed), adds Start Menu and
# Desktop shortcuts and an entry in Settings > Apps so it can be uninstalled.
param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\Quaker 3D'),
    [switch]$NoShortcuts, [switch]$NoRegister, [switch]$Silent
)
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot 'game'
if (-not (Test-Path (Join-Path $src 'Quaker3D.exe'))) { throw "Quaker3D.exe was not found next to this installer. Unzip the whole archive first." }

Write-Host "Installing to $InstallDir"
Get-Process Quaker3D -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$InstallDir*" } | Stop-Process -Force
New-Item -ItemType Directory -Force $InstallDir | Out-Null
Copy-Item -Path (Join-Path $src '*') -Destination $InstallDir -Recurse -Force
Copy-Item (Join-Path $PSScriptRoot 'Uninstall.ps1') $InstallDir -Force
$exe = Join-Path $InstallDir 'Quaker3D.exe'

if (-not $NoShortcuts) {
    $sh = New-Object -ComObject WScript.Shell
    $menu = Join-Path ([Environment]::GetFolderPath('Programs')) 'Quaker 3D.lnk'
    $desk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Quaker 3D.lnk'
    foreach ($p in @($menu, $desk)) {
        $l = $sh.CreateShortcut($p); $l.TargetPath = $exe; $l.WorkingDirectory = $InstallDir; $l.IconLocation = "$exe,0"; $l.Description = 'Quaker 3D'; $l.Save()
    }
    Write-Host 'Shortcuts added to the Start Menu and Desktop.'
}
if (-not $NoRegister) {
    $key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Quaker3D'
    New-Item -Path $key -Force | Out-Null
    $size = [int]((Get-ChildItem $InstallDir -Recurse -File | Measure-Object Length -Sum).Sum / 1KB)
    $props = @{
        DisplayName = 'Quaker 3D'; DisplayVersion = '1.0'; Publisher = 'Quaker 3D'; InstallLocation = $InstallDir; DisplayIcon = $exe
        UninstallString = "powershell -NoProfile -ExecutionPolicy Bypass -File `"$InstallDir\Uninstall.ps1`""; EstimatedSize = $size
    }
    foreach ($k in $props.Keys) { Set-ItemProperty -Path $key -Name $k -Value $props[$k] }
    Set-ItemProperty -Path $key -Name NoModify -Value 1 -Type DWord; Set-ItemProperty -Path $key -Name NoRepair -Value 1 -Type DWord
}
Write-Host ''
Write-Host 'Quaker 3D is installed.'
if (-not $Silent) {
    $a = Read-Host 'Start the game now? (Y/N)'
    if ($a -match '^[Yy]') { Start-Process $exe -WorkingDirectory $InstallDir }
}
