@echo off
setlocal
chcp 65001 >nul
set "PS_EXE=powershell.exe"
where pwsh.exe >nul 2>nul
if not errorlevel 1 set "PS_EXE=pwsh.exe"
%PS_EXE% -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Create-SavePresets.ps1" %*
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" goto :pause
if "%~1"=="" goto :pause
exit /b %RC%
:pause
echo.
pause
exit /b %RC%
