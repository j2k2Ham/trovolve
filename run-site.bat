@echo off
rem Starts Trovolve on Windows for development and opens the page in the browser: double-click it, or run it
rem from a Command Prompt. It runs dev-start.ps1, which builds and starts the service (port 7071) and the
rem page's development server (port 3000, or the next free one). Ctrl+C stops both. Running it again while a
rem copy runs stops that copy first, so it is also how to restart.
rem
rem   run-site.bat             build, start and open the browser
rem   run-site.bat --no-build  start what was last built
rem   run-site.bat --no-open   do not open the browser
rem   run-site.bat --stop      stop a copy that is running, and exit
rem
rem Needs the .NET 11 SDK and Node. Uses PowerShell 7 (pwsh) when it is installed, else Windows PowerShell.

setlocal
cd /d "%~dp0"

set "ARGS=-Open"
:next
if "%~1"=="" goto run
if /i "%~1"=="--no-build" (set "ARGS=%ARGS% -NoBuild" & shift & goto next)
if /i "%~1"=="--no-open" (set "ARGS=%ARGS:-Open=%" & shift & goto next)
if /i "%~1"=="--stop" (set "ARGS=-Stop" & goto run)
if /i "%~1"=="--help" goto help
if /i "%~1"=="-h" goto help
echo Unknown option: %~1 (try --help)
exit /b 2

:help
for /f "tokens=1* delims=" %%L in ('findstr /b /c:"rem   run-site" "%~f0"') do (
  set "line=%%L"
  setlocal enabledelayedexpansion
  echo !line:~4!
  endlocal
)
exit /b 0

:run
where pwsh >nul 2>nul
if errorlevel 1 (set "PS=powershell") else (set "PS=pwsh")
%PS% -NoProfile -ExecutionPolicy Bypass -File "%~dp0dev-start.ps1" %ARGS%
set "CODE=%ERRORLEVEL%"
rem Keeps a double-clicked window open long enough to read why it stopped.
if not "%CODE%"=="0" pause
exit /b %CODE%
