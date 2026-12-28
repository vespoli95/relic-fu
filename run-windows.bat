@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0setup-windows.ps1" -Run %*
if errorlevel 1 (
    echo.
    echo Relic Rumble Windows setup/launch failed. See messages above.
    pause
    exit /b 1
)
endlocal
