@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0setup-windows.ps1" -OpenEditor %*
if errorlevel 1 (
    echo.
    echo Failed to open Relic Rumble in Unity Editor. See messages above.
    pause
    exit /b 1
)
endlocal
