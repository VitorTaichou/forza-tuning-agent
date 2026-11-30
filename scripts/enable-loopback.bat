@echo off
setlocal EnableExtensions DisableDelayedExpansion

rem OPTIONAL. Only for Forza Horizon 5 installed from the Microsoft Store or the Xbox app.
rem
rem Store apps are not allowed to send network traffic to 127.0.0.1 by default, so the
rem game's Data Out never reaches the agent. This script adds a loopback exemption for
rem the game. The Steam version does not need it.
rem
rem This is the only script of the agent that asks for administrator rights.
rem It runs a single Windows command and changes nothing else.

set "PACKAGE=microsoft.624F8B84B80_8wekyb3d8bbwe"

fltmc >nul 2>&1
if not errorlevel 1 goto :elevated

echo Administrator rights are needed to add the loopback exemption.
echo Windows will ask for confirmation.
set "FTA_SELF=%~f0"
powershell.exe -NoProfile -Command "Start-Process -FilePath $env:FTA_SELF -Verb RunAs"
exit /b

:elevated
echo Allowing Forza Horizon 5 (Microsoft Store) to send Data Out to 127.0.0.1 ...
CheckNetIsolation.exe LoopbackExempt -a -n="%PACKAGE%"
if errorlevel 1 goto :failed
echo.
echo Done. Restart the game.
echo To undo: CheckNetIsolation.exe LoopbackExempt -d -n="%PACKAGE%"
pause
exit /b 0

:failed
echo.
echo The exemption could not be added.
pause
exit /b 1
