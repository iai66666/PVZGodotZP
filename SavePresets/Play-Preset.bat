@echo off
setlocal
chcp 65001 >nul
set "PS_EXE=powershell.exe"
where pwsh.exe >nul 2>nul
if not errorlevel 1 set "PS_EXE=pwsh.exe"
rem Select a save preset (interactive menu or pass a level like 1-8 or 8).
rem Default Mode=Direct: launches LevelScene for the chosen level with the isolated preset profile.
rem All arguments are forwarded to Start-SavePreset.ps1, e.g. -Mode AdventureAuto -Wait -LogPath x.log.
%PS_EXE% -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Start-SavePreset.ps1" %*
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" goto :failed
exit /b %RC%
:failed
echo.
pause
exit /b %RC%
