@echo off
setlocal
title CA-PMS Backend Server (Port 5000)

set "ROOT_DIR=%~dp0"
if "%ROOT_DIR:~-1%"=="\" set "ROOT_DIR=%ROOT_DIR:~0,-1%"

if exist "%USERPROFILE%\.dotnet\dotnet.exe" (
    set "PATH=%USERPROFILE%\.dotnet;%PATH%"
)
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "ASPNETCORE_ENVIRONMENT=Development"

powershell -NoProfile -Command "try { $c = New-Object System.Net.Sockets.TcpClient('127.0.0.1', 5000); $c.Close(); exit 0 } catch { exit 1 }"
if %ERRORLEVEL%==0 (
    echo [CA-PMS] Backend server is already running on http://127.0.0.1:5000
    pause
    exit /b 0
)

cd /d "%ROOT_DIR%\backend"
if errorlevel 1 (
    echo [ERROR] Could not find backend folder at "%ROOT_DIR%\backend".
    pause
    exit /b 1
)

echo [CA-PMS] Starting backend prototype server on http://127.0.0.1:5000 ...
if exist "src\CaPms.Api\bin\Debug\net10.0\CaPms.Api.dll" (
    dotnet "src\CaPms.Api\bin\Debug\net10.0\CaPms.Api.dll" --prototype --urls http://127.0.0.1:5000
) else (
    dotnet run --project src\CaPms.Api -- --prototype --urls http://127.0.0.1:5000
)

if errorlevel 1 (
    echo.
    echo [ERROR] Backend server stopped with exit code %ERRORLEVEL%.
    pause
    exit /b %ERRORLEVEL%
)
