@echo off
setlocal EnableExtensions DisableDelayedExpansion

rem Removes the Forza Tuning Agent of the current user: stops it, removes the
rem startup shortcut and deletes its folder. Needs no administrator rights.

set "EXE=ForzaTuningAgent.exe"
set "TARGET=%LOCALAPPDATA%\ForzaTuningAgent"
set "SHORTCUT=%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\Forza Tuning Agent.lnk"
set "MENU=%APPDATA%\Microsoft\Windows\Start Menu\Programs\Forza Tuning Agent"

rem A script cannot delete the folder it is running from: when started from the
rem installed copy, continue from a copy in the temporary folder.
if /I not "%~dp0"=="%TARGET%\" goto :run
copy /Y "%~f0" "%TEMP%\ForzaTuningAgent-uninstall.bat" >nul
if errorlevel 1 goto :run
cd /d "%TEMP%"
"%TEMP%\ForzaTuningAgent-uninstall.bat"

:run
echo Forza Tuning Agent - uninstall
echo.

taskkill /IM "%EXE%" /F >nul 2>&1
if exist "%SHORTCUT%" del /F /Q "%SHORTCUT%"
if exist "%MENU%" rmdir /S /Q "%MENU%"

set "TRIES=0"
:remove_retry
if not exist "%TARGET%" goto :removed
rmdir /S /Q "%TARGET%" >nul 2>&1
if not exist "%TARGET%" goto :removed
set /a TRIES+=1
if %TRIES% GEQ 10 goto :failed
ping -n 2 127.0.0.1 >nul
goto :remove_retry

:removed
echo The agent was removed.
echo If you ran enable-loopback.bat, undo it from an administrator prompt with:
echo   CheckNetIsolation.exe LoopbackExempt -d -n="microsoft.624F8B84B80_8wekyb3d8bbwe"
if not defined FORZA_TUNING_NO_PAUSE pause
exit /b 0

:failed
echo Could not delete %TARGET%
echo Close any program using that folder and run this script again.
if not defined FORZA_TUNING_NO_PAUSE pause
exit /b 1
