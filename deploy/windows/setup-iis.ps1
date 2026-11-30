param(
    [string]$SiteName = "CA-PMS",
    [string]$FrontendDistPath = "C:\inetpub\capms-web",
    [string]$VaultPath = "C:\ProgramData\CaPms\Vault"
)

$ErrorActionPreference = "Stop"
Import-Module WebAdministration

New-Item -ItemType Directory -Force -Path $FrontendDistPath | Out-Null
New-Item -ItemType Directory -Force -Path $VaultPath | Out-Null

if (-not (Test-Path "IIS:\AppPools\$SiteName")) {
    New-WebAppPool -Name $SiteName
}
Set-ItemProperty "IIS:\AppPools\$SiteName" -Name managedRuntimeVersion -Value ""

if (-not (Test-Path "IIS:\Sites\$SiteName")) {
    New-Website -Name $SiteName -PhysicalPath $FrontendDistPath -ApplicationPool $SiteName -Port 443 -Ssl
}

# Restrict Document Vault NTFS permissions strictly to SYSTEM, Administrators, and IIS AppPool identity
icacls $VaultPath /inheritance:r /grant:r "SYSTEM:(OI)(CI)F" "Administrators:(OI)(CI)F" "IIS AppPool\${SiteName}:(OI)(CI)M" | Out-Null
Write-Host "IIS site '$SiteName' and Vault ACLs configured at '$VaultPath'."
