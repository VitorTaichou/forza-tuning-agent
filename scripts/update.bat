@echo off
setlocal EnableExtensions DisableDelayedExpansion

rem Updates the Forza Tuning Agent in the folder this script is in: downloads the zip of
rem the latest release from GitHub, checks its SHA-256 against the published SHA256SUMS
rem and replaces the files of this folder. Needs no administrator rights.
rem
rem The agent never runs this by itself. It only happens when you start this script.

set "REPO=VitorTaichou/forza-tuning-agent"
set "ASSET=ForzaTuningAgent-win-x64.zip"
set "FOLDER=ForzaTuningAgent-win-x64"
set "EXE=ForzaTuningAgent.exe"
set "BASE=https://github.com/%REPO%/releases/latest/download"
set "STARTUP=%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\Forza Tuning Agent.lnk"

rem This file is one of those replaced, so the work is done by a copy of it in the
rem temporary folder, which is told which folder to update.
if not "%~1"=="" goto :run
set "HERE=%~dp0"
if "%HERE:~-1%"=="\" set "HERE=%HERE:~0,-1%"
copy /Y "%~f0" "%TEMP%\ForzaTuningAgent-update.bat" >nul
if errorlevel 1 goto :no_copy
cd /d "%TEMP%"
"%TEMP%\ForzaTuningAgent-update.bat" "%HERE%"

:no_copy
echo Could not prepare the update in %TEMP%
if not defined FORZA_TUNING_NO_PAUSE pause
exit /b 1

:run
set "DEST=%~1"
rem Not named ForzaTuningAgent-update-*: that is how install.bat recognizes the updater of 0.1.1.
set "WORK=%TEMP%\ForzaTuningAgent-download-%RANDOM%%RANDOM%"

echo Forza Tuning Agent - update
echo Folder: %DEST%
echo.

if not exist "%DEST%\%EXE%" goto :failed
mkdir "%WORK%"
if errorlevel 1 goto :failed

echo Downloading the latest release from github.com/%REPO% ...
curl.exe --fail --silent --show-error --location --proto "=https" --tlsv1.2 -o "%WORK%\%ASSET%" "%BASE%/%ASSET%"
if errorlevel 1 goto :download_failed
curl.exe --fail --silent --show-error --location --proto "=https" --tlsv1.2 -o "%WORK%\SHA256SUMS" "%BASE%/SHA256SUMS"
if errorlevel 1 goto :download_failed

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

tar.exe -xf "%WORK%\%ASSET%" -C "%WORK%"
if errorlevel 1 goto :failed
if not exist "%WORK%\%FOLDER%\%EXE%" goto :failed

fc /B "%DEST%\%EXE%" "%WORK%\%FOLDER%\%EXE%" >nul 2>&1
if errorlevel 1 goto :replace
echo.
echo The agent is already up to date.
goto :done

:replace
taskkill /IM "%EXE%" /F >nul 2>&1
set "TRIES=0"
:copy_retry
copy /Y "%WORK%\%FOLDER%\%EXE%" "%DEST%\%EXE%" >nul 2>&1
if not errorlevel 1 goto :copied
set /a TRIES+=1
if %TRIES% GEQ 10 goto :copy_failed
ping -n 2 127.0.0.1 >nul
goto :copy_retry

:copied
copy /Y "%WORK%\%FOLDER%\*.bat" "%DEST%\" >nul
copy /Y "%WORK%\%FOLDER%\README.txt" "%DEST%\" >nul 2>&1
echo.
echo Updated.

rem Set up to start with Windows: refresh the shortcuts too. Otherwise just start it again.
if not exist "%STARTUP%" goto :just_start
set "FTA_KEEP_PAUSE=%FORZA_TUNING_NO_PAUSE%"
set "FORZA_TUNING_NO_PAUSE=1"
call "%DEST%\install.bat" >nul
set "FORZA_TUNING_NO_PAUSE=%FTA_KEEP_PAUSE%"
goto :started
:just_start
start "" /D "%DEST%" "%DEST%\%EXE%"
:started
echo The agent is running again from %DEST%

:done
rmdir /S /Q "%WORK%" >nul 2>&1
if not defined FORZA_TUNING_NO_PAUSE pause
exit /b 0

:download_failed
echo.
echo Could not download the release. Check your internet connection, or download the zip from
echo https://github.com/%REPO%/releases/latest
goto :cleanup_failed

:checksum_failed
echo.
echo The downloaded file does not match its published SHA-256. Nothing was changed.
goto :cleanup_failed

:copy_failed
echo.
echo Could not replace %DEST%\%EXE%
echo The agent was stopped. Close any program using that folder and run the update again.
goto :cleanup_failed

:failed
echo.
echo The update failed. Nothing was changed.

:cleanup_failed
if exist "%WORK%" rmdir /S /Q "%WORK%" >nul 2>&1
if not defined FORZA_TUNING_NO_PAUSE pause
exit /b 1
