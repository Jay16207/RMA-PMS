# Checks Windows Server prerequisites for CA-PMS (.NET 10 Hosting Bundle, PostgreSQL, IIS)
$ErrorActionPreference = "Stop"

Write-Host "Checking .NET 10 runtime..."
dotnet --list-runtimes

Write-Host "Checking PostgreSQL client..."
if (Get-Command psql -ErrorAction SilentlyContinue) { psql --version } else { Write-Warning "PostgreSQL CLI (psql) not found on PATH." }

Write-Host "Checking IIS Features (Web-Server + URL Rewrite/ARR)..."
if (Get-Command Get-WindowsFeature -ErrorAction SilentlyContinue) {
    Get-WindowsFeature Web-Server, Web-WebSockets, Web-Http-Redirect
} else {
    Write-Host "Run on Windows Server to validate ServerManager roles, or install IIS + URL Rewrite + ARR 3.0."
}
