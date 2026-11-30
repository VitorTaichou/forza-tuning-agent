@echo off
setlocal EnableExtensions DisableDelayedExpansion

rem Stops using the Forza Tuning Agent: stops it and removes its shortcuts (start with
rem Windows and Start menu). The agent is portable, so this folder is all there is left:
rem delete it to remove the agent completely. Needs no administrator rights.

set "EXE=ForzaTuningAgent.exe"
set "HERE=%~dp0"
if "%HERE:~-1%"=="\" set "HERE=%HERE:~0,-1%"
set "PROGRAMS=%APPDATA%\Microsoft\Windows\Start Menu\Programs"
set "MENU=%PROGRAMS%\Forza Tuning Agent"
set "STARTUP=%PROGRAMS%\Startup\Forza Tuning Agent.lnk"

echo Forza Tuning Agent - uninstall
echo.

taskkill /IM "%EXE%" /F >nul 2>&1
if exist "%STARTUP%" del /F /Q "%STARTUP%"
if exist "%MENU%" rmdir /S /Q "%MENU%"

echo The agent was stopped and no longer starts with Windows.
echo Its shortcuts were removed from the Start menu.
echo.
echo To remove it completely, delete this folder:
echo   %HERE%
echo.
echo If you ran enable-loopback.bat, undo it from an administrator prompt with:
echo   CheckNetIsolation.exe LoopbackExempt -d -n="microsoft.624F8B84B80_8wekyb3d8bbwe"
if not defined FORZA_TUNING_NO_PAUSE pause
exit /b 0
