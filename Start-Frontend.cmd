@echo off
setlocal
title CA-PMS Frontend Server (Port 5173)

set "ROOT_DIR=%~dp0"
if "%ROOT_DIR:~-1%"=="\" set "ROOT_DIR=%ROOT_DIR:~0,-1%"

if exist "%USERPROFILE%\.nodejs\node.exe" (
    set "PATH=%USERPROFILE%\.nodejs;%PATH%"
)

powershell -NoProfile -Command "try { $c = New-Object System.Net.Sockets.TcpClient('127.0.0.1', 5173); $c.Close(); exit 0 } catch { exit 1 }"
if %ERRORLEVEL%==0 (
    echo [CA-PMS] Frontend dev server is already running on http://localhost:5173
    pause
    exit /b 0
)

cd /d "%ROOT_DIR%\frontend"
if errorlevel 1 (
    echo [ERROR] Could not find frontend folder at "%ROOT_DIR%\frontend".
    pause
    exit /b 1
)

echo [CA-PMS] Starting Vite dev server on http://localhost:5173 ...
call npm run dev
if errorlevel 1 (
    echo.
    echo [ERROR] Frontend dev server stopped with exit code %ERRORLEVEL%.
    pause
    exit /b %ERRORLEVEL%
)
