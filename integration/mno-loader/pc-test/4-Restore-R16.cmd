@echo off
setlocal
set "POWERSHELL_TELEMETRY_OPTOUT=1"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0.\4-Restore-R16.ps1" %*
set "mnoExitCode=%ERRORLEVEL%"
if not "%mnoExitCode%"=="0" echo Step 4 stopped. Keep the message above for review.
pause
exit /b %mnoExitCode%
