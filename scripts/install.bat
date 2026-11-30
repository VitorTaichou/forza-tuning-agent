@echo off
setlocal EnableExtensions DisableDelayedExpansion

rem Sets the Forza Tuning Agent up to run from the folder this script is in.
rem The agent is portable: nothing is copied anywhere. This script only:
rem   - makes the agent in this folder start with Windows (a shortcut in the Startup folder);
rem   - adds a "Forza Tuning Agent" folder to the Start menu, with shortcuts to update it,
rem     to stop using it and to open this folder;
rem   - starts the agent.
rem It downloads nothing and never asks for administrator rights.

set "EXE=ForzaTuningAgent.exe"
set "HERE=%~dp0"
if "%HERE:~-1%"=="\" set "HERE=%HERE:~0,-1%"
set "PROGRAMS=%APPDATA%\Microsoft\Windows\Start Menu\Programs"
set "MENU=%PROGRAMS%\Forza Tuning Agent"
set "STARTUP=%PROGRAMS%\Startup\Forza Tuning Agent.lnk"

rem Version 0.1.1 was not portable: it lived in this fixed folder, and its updater runs the
rem install.bat of the new version from a temporary folder named ForzaTuningAgent-update-*.
set "OLD_HOME=%LOCALAPPDATA%\ForzaTuningAgent"
set "REST=%HERE:\ForzaTuningAgent-update-=%"
if not "%REST%"=="%HERE%" goto :from_old_updater

echo Forza Tuning Agent - set up in this folder
echo.

if not exist "%HERE%\%EXE%" goto :not_extracted

rem A folder inside the temporary folder would disappear, and the agent with it.
call set "REST=%%HERE:%TEMP%=%%"
if not "%REST%"=="%HERE%" goto :temporary_folder

rem Where the agent ran from until now, when that is another folder.
set "FTA_STARTUP=%STARTUP%"
set "FTA_HERE=%HERE%"
set "FTA_NOTE=%TEMP%\ForzaTuningAgent-previous-%RANDOM%.txt"
set "PREVIOUS="
powershell.exe -NoProfile -Command "$p = $env:FTA_STARTUP; if (Test-Path -LiteralPath $p) { $old = Split-Path -Parent (New-Object -ComObject WScript.Shell).CreateShortcut($p).TargetPath; if ($old -and ($old -ne $env:FTA_HERE) -and (Test-Path -LiteralPath $old)) { [IO.File]::WriteAllText($env:FTA_NOTE, $old) } }"
if exist "%FTA_NOTE%" set /p PREVIOUS=<"%FTA_NOTE%"
if exist "%FTA_NOTE%" del /F /Q "%FTA_NOTE%"

rem Only one agent can run at a time: stop whichever copy is running.
taskkill /IM "%EXE%" /F >nul 2>&1

if not exist "%MENU%" mkdir "%MENU%"
set "FTA_DIR=%HERE%"

set "FTA_SHORTCUT=%STARTUP%"
set "FTA_TARGET=%HERE%\%EXE%"
set "FTA_TEXT=Forza Tuning Agent"
call :shortcut
if errorlevel 1 goto :failed

set "FTA_SHORTCUT=%MENU%\Update Forza Tuning Agent.lnk"
set "FTA_TARGET=%HERE%\update.bat"
set "FTA_TEXT=Download the latest Forza Tuning Agent into its folder"
call :shortcut

set "FTA_SHORTCUT=%MENU%\Uninstall Forza Tuning Agent.lnk"
set "FTA_TARGET=%HERE%\uninstall.bat"
set "FTA_TEXT=Stop the Forza Tuning Agent and remove its shortcuts"
call :shortcut

set "FTA_SHORTCUT=%MENU%\Forza Tuning Agent folder.lnk"
set "FTA_TARGET=%HERE%"
set "FTA_TEXT=The folder the Forza Tuning Agent runs from"
call :shortcut

rem The agent may have been stopped a moment ago and still hold its ports.
ping -n 2 127.0.0.1 >nul
start "" /D "%HERE%" "%HERE%\%EXE%"

echo Done. The agent is running.
echo.
echo   Where:    %HERE%
echo             The agent runs from this folder. Nothing was copied anywhere else.
echo             Keep the folder. If you move it, run install.bat again from the new place.
echo   Window:   none. It runs in the background and starts with Windows.
echo   State:    shown on the Telemetry screen of https://forza-tuning.vercel.app
echo   Later:    search the Start menu for "Forza Tuning Agent" to update it,
echo             stop using it or open this folder.
if not defined PREVIOUS goto :previous_done
echo.
echo The copy in this other folder is no longer used. You can delete that folder:
echo   %PREVIOUS%
:previous_done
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

:from_old_updater
rem Started by the updater of version 0.1.1: put the new files where that version lives,
rem and set the agent up from there.
if not exist "%OLD_HOME%\%EXE%" goto :failed
taskkill /IM "%EXE%" /F >nul 2>&1
set "TRIES=0"
:old_copy_retry
copy /Y "%HERE%\%EXE%" "%OLD_HOME%\%EXE%" >nul 2>&1
if not errorlevel 1 goto :old_copied
set /a TRIES+=1
if %TRIES% GEQ 10 goto :failed
ping -n 2 127.0.0.1 >nul
goto :old_copy_retry
:old_copied
copy /Y "%HERE%\*.bat" "%OLD_HOME%\" >nul
copy /Y "%HERE%\README.txt" "%OLD_HOME%\" >nul 2>&1
"%OLD_HOME%\install.bat"

:not_extracted
echo %EXE% was not found next to this script.
echo.
echo Extract the whole zip first: right-click the zip, choose "Extract All",
echo then run install.bat from the extracted folder.
if not defined FORZA_TUNING_NO_PAUSE pause
exit /b 1

:temporary_folder
echo This folder is inside the temporary folder of Windows, which gets cleaned up:
echo   %HERE%
echo.
echo Move the whole folder to where you want to keep the agent, for example your
echo Documents folder, and run install.bat from there.
if not defined FORZA_TUNING_NO_PAUSE pause
exit /b 1

:failed
echo.
echo The setup failed.
if not defined FORZA_TUNING_NO_PAUSE pause
exit /b 1
