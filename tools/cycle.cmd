@echo off
setlocal
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0cycle.ps1" %*
endlocal
