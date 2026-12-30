@echo off
setlocal EnableExtensions
cd /d "%~dp0"

rem Reading the game process requires Administrator (see README).
net session >nul 2>&1
if errorlevel 1 (
    echo Requesting Administrator so the overlay can read the game process...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    if errorlevel 1 (
        echo.
        echo Administrator approval was cancelled.
        pause
    )
    exit /b
)

where dotnet >nul 2>&1
if errorlevel 1 (
    echo The .NET 10 SDK is required to build this project.
    echo Install it from https://dotnet.microsoft.com/download
    pause
    exit /b 1
)

rem A running overlay locks its output and makes the next build fail.
taskkill /F /IM POE2Radar.Overlay.exe >nul 2>&1
timeout /t 1 /nobreak >nul

echo Building POE2Radar...
dotnet build "%~dp0POE2Radar.slnx" -c Debug --nologo
if errorlevel 1 (
    echo.
    echo Build failed.
    pause
    exit /b 1
)

set "EXE=%~dp0src\POE2Radar.Overlay\bin\Debug\net10.0-windows\POE2Radar.Overlay.exe"
if not exist "%EXE%" (
    echo.
    echo Overlay executable was not found:
    echo   %EXE%
    pause
    exit /b 1
)

echo.
echo Launching overlay. Path of Exile 2 should already be running, and you should be in a zone.
echo Exit: system-tray icon -^> Exit, F9, or close this window.
echo.

"%EXE%"
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" (
    echo.
    echo Overlay exited with code %RC%.
    pause
)
exit /b %RC%
