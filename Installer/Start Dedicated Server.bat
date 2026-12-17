@echo off
rem Runs Quaker 3D as a dedicated server: no window, no player. Everyone joins it from their own game.
rem Usage: double-click, or run  "Start Dedicated Server.bat" coop | pvp | team
setlocal
cd /d "%~dp0"
set MODE=%1
if "%MODE%"=="" (
  echo.
  echo  Quaker 3D dedicated server
  echo    1 = Co-op      2 = PvP Deathmatch      3 = Team Battle
  set /p CH= Choose 1, 2 or 3 [1]: 
  set MODE=coop
  if "%CH%"=="2" set MODE=pvp
  if "%CH%"=="3" set MODE=team
)
echo.
echo  Starting the %MODE% server on UDP port 7777.
echo  Windows may ask to allow it through the firewall: click Allow.
echo  Players join with this computer's address (over Tailscale use its 100.x address).
echo  Press Enter in this window to stop the server.
echo.
powershell -NoProfile -ExecutionPolicy Bypass -Command "$p = Start-Process -FilePath '%~dp0Quaker3D.exe' -ArgumentList '-batchmode','-nographics','-dedicated','%MODE%','-logFile','%~dp0server.log' -PassThru; Read-Host | Out-Null; if (-not $p.HasExited) { Stop-Process -Id $p.Id }"
echo  Server stopped.
