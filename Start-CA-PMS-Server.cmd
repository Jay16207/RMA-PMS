@echo off
setlocal
title CA-PMS Offline Team Server (Port 5000)

set "ROOT_DIR=%~dp0"
if "%ROOT_DIR:~-1%"=="\" set "ROOT_DIR=%ROOT_DIR:~0,-1%"

if exist "%USERPROFILE%\.dotnet\dotnet.exe" (
    set "PATH=%USERPROFILE%\.dotnet;%PATH%"
)
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "ASPNETCORE_ENVIRONMENT=Production"
set "CAPMS_ALLOW_HTTP=true"

:: Check if our unified server is already running on port 5000
powershell -NoProfile -Command "$listeners = Get-NetTCPConnection -LocalPort 5000 -State Listen -ErrorAction SilentlyContinue; if (-not $listeners) { exit 1 }; try { $r = Invoke-WebRequest -Uri 'http://127.0.0.1:5000/api/v1/health' -UseBasicParsing -TimeoutSec 2; if ($r.StatusCode -eq 200) { exit 0 } } catch {}; exit 1"
if %ERRORLEVEL%==0 (
    echo ============================================================================
    echo   CA-PMS Offline Team Server is ALREADY RUNNING on port 5000
    echo ============================================================================
    echo   Local URL : http://localhost:5000
    powershell -NoProfile -Command "$ips = Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object { $_.IPAddress -ne '127.0.0.1' -and $_.PrefixOrigin -ne 'WellKnown' } | Select-Object -ExpandProperty IPAddress; foreach ($ip in $ips) { Write-Host ('  Team URL  : http://' + $ip + ':5000') }"
    echo   Demo Pass : CaPms@Demo2026!
    echo ============================================================================
    echo.
    echo [CA-PMS] Opening http://localhost:5000 in your browser...
    start "" "http://localhost:5000"
    echo.
    echo The server continues running in the background.
    echo Press any key to close this launcher window...
    pause >nul
    exit /b 0
)

cd /d "%ROOT_DIR%\backend"
if errorlevel 1 (
    echo [ERROR] Could not find backend folder at "%ROOT_DIR%\backend".
    pause
    exit /b 1
)

:: Ensure Windows Firewall allows TCP 5000 if running with privileges
netsh advfirewall firewall show rule name="CA-PMS Server (TCP 5000)" >nul 2>&1
if %ERRORLEVEL% NEQ 0 (
    netsh advfirewall firewall add rule name="CA-PMS Server (TCP 5000)" dir=in action=allow protocol=TCP localport=5000 >nul 2>&1
)

echo ============================================================================
echo   CA-PMS Offline Team Server (Unified UI + Backend)
echo ============================================================================
echo   Local URL : http://localhost:5000
powershell -NoProfile -Command "$ips = Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object { $_.IPAddress -ne '127.0.0.1' -and $_.PrefixOrigin -ne 'WellKnown' } | Select-Object -ExpandProperty IPAddress; foreach ($ip in $ips) { Write-Host ('  Team URL  : http://' + $ip + ':5000') }"
echo   Database  : %ROOT_DIR%\backend\data\capms_prototype_v2.db
echo   Demo Pass : CaPms@Demo2026!
echo   Note      : Keep this window open while your team is using CA-PMS.
echo ============================================================================
echo.

:: Wait for /api/v1/health in background, then open the browser automatically
start "" /b powershell -NoProfile -WindowStyle Hidden -Command "$deadline = (Get-Date).AddSeconds(30); while ((Get-Date) -lt $deadline) { try { $r = Invoke-WebRequest -Uri 'http://127.0.0.1:5000/api/v1/health' -UseBasicParsing -TimeoutSec 2; if ($r.StatusCode -eq 200) { Start-Process 'http://localhost:5000'; exit 0 } } catch {}; Start-Sleep -Milliseconds 500 }"

if exist "src\CaPms.Api\bin\Release\net10.0\CaPms.Api.dll" (
    dotnet "src\CaPms.Api\bin\Release\net10.0\CaPms.Api.dll" --prototype --allow-http --urls http://0.0.0.0:5000
) else if exist "src\CaPms.Api\bin\Debug\net10.0\CaPms.Api.dll" (
    dotnet "src\CaPms.Api\bin\Debug\net10.0\CaPms.Api.dll" --prototype --allow-http --urls http://0.0.0.0:5000
) else (
    dotnet run --project src\CaPms.Api -- --prototype --allow-http --urls http://0.0.0.0:5000
)

if errorlevel 1 (
    echo.
    echo [ERROR] CA-PMS Server stopped with exit code %ERRORLEVEL%.
    pause
    exit /b %ERRORLEVEL%
)
