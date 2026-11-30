@echo off
setlocal EnableExtensions DisableDelayedExpansion

rem Updates the Forza Tuning Agent to the latest release: downloads the release zip
rem from GitHub, checks its SHA-256 against the published SHA256SUMS, and runs the
rem install.bat that comes inside it. Needs no administrator rights.
rem
rem The agent never runs this by itself. It only happens when you start this script.

set "REPO=VitorTaichou/forza-tuning-agent"
set "ASSET=ForzaTuningAgent-win-x64.zip"
set "FOLDER=ForzaTuningAgent-win-x64"
set "EXE=ForzaTuningAgent.exe"
set "TARGET=%LOCALAPPDATA%\ForzaTuningAgent"
set "BASE=https://github.com/%REPO%/releases/latest/download"

rem The installer replaces this file: when started from the installed copy,
rem continue from a copy in the temporary folder.
if /I not "%~dp0"=="%TARGET%\" goto :run
copy /Y "%~f0" "%TEMP%\ForzaTuningAgent-update.bat" >nul
if errorlevel 1 goto :run
cd /d "%TEMP%"
"%TEMP%\ForzaTuningAgent-update.bat"

:run
set "WORK=%TEMP%\ForzaTuningAgent-update-%RANDOM%%RANDOM%"

echo Forza Tuning Agent - update
echo.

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
if not exist "%WORK%\%FOLDER%\install.bat" goto :failed
if not exist "%WORK%\%FOLDER%\%EXE%" goto :failed

if not exist "%TARGET%\%EXE%" goto :install
fc /B "%TARGET%\%EXE%" "%WORK%\%FOLDER%\%EXE%" >nul 2>&1
if errorlevel 1 goto :install
echo.
echo The agent is already up to date.
goto :done

:install
echo.
set "FTA_KEEP_PAUSE=%FORZA_TUNING_NO_PAUSE%"
set "FORZA_TUNING_NO_PAUSE=1"
call "%WORK%\%FOLDER%\install.bat"
set "RESULT=%ERRORLEVEL%"
set "FORZA_TUNING_NO_PAUSE=%FTA_KEEP_PAUSE%"
if not "%RESULT%"=="0" goto :cleanup_failed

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

:failed
echo.
echo The update failed. Nothing was changed.

:cleanup_failed
if exist "%WORK%" rmdir /S /Q "%WORK%" >nul 2>&1
if not defined FORZA_TUNING_NO_PAUSE pause
exit /b 1
