@echo off
setlocal EnableExtensions DisableDelayedExpansion

rem Installs the Forza Tuning Agent for the current user, from the files extracted
rem from the release zip. It downloads nothing and never asks for administrator rights.
rem It writes only to:
rem   %LOCALAPPDATA%\ForzaTuningAgent                      the program, update.bat, uninstall.bat
rem   Start Menu\Programs\Startup\Forza Tuning Agent.lnk   start with Windows
rem   Start Menu\Programs\Forza Tuning Agent\              shortcuts to update and uninstall

set "EXE=ForzaTuningAgent.exe"
set "TARGET=%LOCALAPPDATA%\ForzaTuningAgent"
set "PROGRAMS=%APPDATA%\Microsoft\Windows\Start Menu\Programs"
set "MENU=%PROGRAMS%\Forza Tuning Agent"
set "SOURCE=%~dp0"

echo Forza Tuning Agent - install
echo.

if not exist "%SOURCE%%EXE%" goto :not_extracted

rem Stop a copy that is already running, so that its file can be replaced.
taskkill /IM "%EXE%" /F >nul 2>&1
if not exist "%TARGET%" mkdir "%TARGET%"
if errorlevel 1 goto :failed

set "TRIES=0"
:copy_retry
copy /Y "%SOURCE%%EXE%" "%TARGET%\%EXE%" >nul 2>&1
if not errorlevel 1 goto :copied
set /a TRIES+=1
if %TRIES% GEQ 10 goto :failed
ping -n 2 127.0.0.1 >nul
goto :copy_retry

:copied
rem Kept with the program, so that it can be updated or removed without the zip.
if exist "%SOURCE%update.bat" copy /Y "%SOURCE%update.bat" "%TARGET%\update.bat" >nul 2>&1
if exist "%SOURCE%uninstall.bat" copy /Y "%SOURCE%uninstall.bat" "%TARGET%\uninstall.bat" >nul 2>&1

if not exist "%MENU%" mkdir "%MENU%"
set "FTA_DIR=%TARGET%"

set "FTA_SHORTCUT=%PROGRAMS%\Startup\Forza Tuning Agent.lnk"
set "FTA_TARGET=%TARGET%\%EXE%"
set "FTA_TEXT=Forza Tuning Agent"
call :shortcut
if errorlevel 1 goto :failed

set "FTA_SHORTCUT=%MENU%\Update Forza Tuning Agent.lnk"
set "FTA_TARGET=%TARGET%\update.bat"
set "FTA_TEXT=Download and install the latest Forza Tuning Agent"
if exist "%FTA_TARGET%" call :shortcut

set "FTA_SHORTCUT=%MENU%\Uninstall Forza Tuning Agent.lnk"
set "FTA_TARGET=%TARGET%\uninstall.bat"
set "FTA_TEXT=Remove the Forza Tuning Agent"
if exist "%FTA_TARGET%" call :shortcut

set "FTA_SHORTCUT=%MENU%\Forza Tuning Agent folder.lnk"
set "FTA_TARGET=%TARGET%"
set "FTA_TEXT=Where the Forza Tuning Agent is installed"
call :shortcut

start "" "%TARGET%\%EXE%"

echo Done. The agent is installed and running.
echo.
echo   Where:    %TARGET%
echo   Window:   none. It runs in the background and starts with Windows.
echo   State:    shown on the Telemetry screen of https://forza-tuning.vercel.app
echo   Later:    search the Start menu for "Forza Tuning Agent" to update it,
echo             remove it or open its folder.
echo.
echo You can delete the folder you extracted.
echo.
echo Next: in the game, turn Data Out on with IP 127.0.0.1 and port 9999.
if defined FORZA_TUNING_NO_PAUSE exit /b 0
echo The Telemetry screen of the site opens when you press a key.
pause
start "" "https://forza-tuning.vercel.app/#/telemetry"
exit /b 0

:shortcut
powershell.exe -NoProfile -Command "$s = (New-Object -ComObject WScript.Shell).CreateShortcut($env:FTA_SHORTCUT); $s.TargetPath = $env:FTA_TARGET; $s.WorkingDirectory = $env:FTA_DIR; $s.Description = $env:FTA_TEXT; $s.Save()"
exit /b %ERRORLEVEL%

:not_extracted
echo %EXE% was not found next to this script.
echo.
echo Extract the whole zip first: right-click the zip, choose "Extract All",
echo then run install.bat from the extracted folder.
if not defined FORZA_TUNING_NO_PAUSE pause
exit /b 1

:failed
echo.
echo The installation failed.
if not defined FORZA_TUNING_NO_PAUSE pause
exit /b 1
