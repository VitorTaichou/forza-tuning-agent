@echo off
setlocal EnableExtensions DisableDelayedExpansion

rem Installs the Forza Tuning Agent for the current user.
rem It never asks for administrator rights and writes only to:
rem   %LOCALAPPDATA%\ForzaTuningAgent                      the program
rem   Start Menu\Programs\Startup\Forza Tuning Agent.lnk   start with Windows
rem
rem If ForzaTuningAgent-win-x64.exe is next to this script, that file is installed.
rem Otherwise the latest release is downloaded from GitHub and its SHA-256 is checked.

set "REPO=VitorTaichou/forza-tuning-agent"
set "ASSET=ForzaTuningAgent-win-x64.exe"
set "EXE=ForzaTuningAgent.exe"
set "TARGET=%LOCALAPPDATA%\ForzaTuningAgent"
set "SHORTCUT=%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\Forza Tuning Agent.lnk"
set "SOURCE=%~dp0"
set "BASE=https://github.com/%REPO%/releases/latest/download"
set "WORK=%TEMP%\ForzaTuningAgent-install-%RANDOM%%RANDOM%"

echo Forza Tuning Agent - install
echo.

mkdir "%WORK%"
if errorlevel 1 goto :failed

if not exist "%SOURCE%%ASSET%" goto :download

echo Using the %ASSET% found next to this script.
copy /Y "%SOURCE%%ASSET%" "%WORK%\%ASSET%" >nul
if errorlevel 1 goto :failed
if exist "%SOURCE%SHA256SUMS" copy /Y "%SOURCE%SHA256SUMS" "%WORK%\SHA256SUMS" >nul
if exist "%WORK%\SHA256SUMS" goto :verify
echo No SHA256SUMS next to the script: the checksum was not verified.
goto :install

:download
echo Downloading the latest release from github.com/%REPO% ...
curl.exe --fail --silent --show-error --location --proto "=https" --tlsv1.2 -o "%WORK%\%ASSET%" "%BASE%/%ASSET%"
if errorlevel 1 goto :download_failed
curl.exe --fail --silent --show-error --location --proto "=https" --tlsv1.2 -o "%WORK%\SHA256SUMS" "%BASE%/SHA256SUMS"
if errorlevel 1 goto :download_failed

:verify
set "HASH="
for /f "skip=1 delims=" %%H in ('certutil -hashfile "%WORK%\%ASSET%" SHA256') do if not defined HASH set "HASH=%%H"
if not defined HASH goto :checksum_failed
set "HASH=%HASH: =%"
rem Each line of SHA256SUMS is "<hash>  <file name>", or "<hash> *<file name>".
findstr /I /B /C:"%HASH%  %ASSET%" "%WORK%\SHA256SUMS" >nul
if not errorlevel 1 goto :verified
findstr /I /B /C:"%HASH% *%ASSET%" "%WORK%\SHA256SUMS" >nul
if errorlevel 1 goto :checksum_failed
:verified
echo Checksum verified.

:install
rem Stop a copy that is already running, so that its file can be replaced.
taskkill /IM "%EXE%" /F >nul 2>&1
if not exist "%TARGET%" mkdir "%TARGET%"
if errorlevel 1 goto :failed

set "TRIES=0"
:copy_retry
copy /Y "%WORK%\%ASSET%" "%TARGET%\%EXE%" >nul 2>&1
if not errorlevel 1 goto :copied
set /a TRIES+=1
if %TRIES% GEQ 10 goto :failed
ping -n 2 127.0.0.1 >nul
goto :copy_retry

:copied
set "FTA_SHORTCUT=%SHORTCUT%"
set "FTA_EXE=%TARGET%\%EXE%"
set "FTA_DIR=%TARGET%"
powershell.exe -NoProfile -Command "$s = (New-Object -ComObject WScript.Shell).CreateShortcut($env:FTA_SHORTCUT); $s.TargetPath = $env:FTA_EXE; $s.WorkingDirectory = $env:FTA_DIR; $s.Description = 'Forza Tuning Agent'; $s.Save()"
if errorlevel 1 goto :failed

start "" "%TARGET%\%EXE%"

rmdir /S /Q "%WORK%" >nul 2>&1
echo.
echo Installed in %TARGET%
echo The agent is running and will start with Windows. It has no window.
echo.
echo Next: in the game, turn Data Out on with IP 127.0.0.1 and port 9999,
echo then open https://forza-tuning.vercel.app and go to Telemetry.
goto :done

:download_failed
echo.
echo Could not download the release. Check your internet connection, or download
echo %ASSET% from https://github.com/%REPO%/releases/latest
echo into the same folder as this script and run it again.
goto :cleanup_failed

:checksum_failed
echo.
echo The downloaded file does not match its published SHA-256. Nothing was installed.
goto :cleanup_failed

:failed
echo.
echo The installation failed. Nothing else was changed.

:cleanup_failed
if exist "%WORK%" rmdir /S /Q "%WORK%" >nul 2>&1
if not defined FORZA_TUNING_NO_PAUSE pause
exit /b 1

:done
if not defined FORZA_TUNING_NO_PAUSE pause
exit /b 0
