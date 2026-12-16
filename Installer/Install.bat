@echo off
title Quaker 3D Setup
echo Installing Quaker 3D...
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install.ps1"
if errorlevel 1 (
  echo.
  echo Setup did not finish. See the message above.
  pause
  exit /b 1
)
