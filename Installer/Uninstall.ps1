# Removes Quaker 3D: shortcuts, the Settings > Apps entry and the installed folder.
param([switch]$Silent)
$dir = $PSScriptRoot
if (-not $Silent) {
    $a = Read-Host "Remove Quaker 3D from $dir ? (Y/N)"
    if ($a -notmatch '^[Yy]') { exit 0 }
}
Get-Process Quaker3D -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$dir*" } | Stop-Process -Force
foreach ($p in @((Join-Path ([Environment]::GetFolderPath('Programs')) 'Quaker 3D.lnk'), (Join-Path ([Environment]::GetFolderPath('Desktop')) 'Quaker 3D.lnk'))) {
    if (Test-Path $p) { Remove-Item $p -Force }
}
Remove-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Quaker3D' -Recurse -Force -ErrorAction SilentlyContinue
# this script lives in the folder being removed, so let a separate process delete it once we have exited
Start-Process cmd -ArgumentList "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q `"$dir`"" -WindowStyle Hidden
Write-Host 'Quaker 3D has been removed.'
