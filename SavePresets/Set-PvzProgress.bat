@echo off
setlocal
chcp 65001 >nul
rem Save-test progress editor wrapper. This is NOT a level launcher.
rem All arguments go to Set-PvzProgress.ps1 unchanged. See PROGRESS-EDITOR.md.
set "PS_EXE=powershell.exe"
where pwsh.exe >nul 2>nul
if not errorlevel 1 set "PS_EXE=pwsh.exe"
%PS_EXE% -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Set-PvzProgress.ps1" %*
set "RC=%ERRORLEVEL%"
if "%~1"=="" goto :usage
exit /b %RC%
:usage
echo.
echo Usage:
echo   Set-PvzProgress.bat -ProfilePath ^<copy.json^> -Before ^<level-id^> [-DryRun]
echo   Set-PvzProgress.bat -ProfilePath ^<copy.json^> -ClearedThrough ^<level-id^> [-DryRun]
echo   Set-PvzProgress.bat -UseDefaultProfile -ClearedThrough ^<level-id^> -DryRun
echo See PROGRESS-EDITOR.md for every option and the safety warnings.
echo.
pause
exit /b %RC%
