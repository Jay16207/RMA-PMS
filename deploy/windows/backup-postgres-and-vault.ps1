param(
    [string]$DatabaseName = "capms_prod",
    [string]$PgUser = "capms_app",
    [string]$VaultPath = "C:\ProgramData\CaPms\Vault",
    [string]$BackupRoot = "D:\Backups\CA-PMS",
    [int]$RetentionDays = 30
)

$ErrorActionPreference = "Stop"
$stamp = (Get-Date).ToUniversalTime().ToString("yyyyMMddTHHmmssZ")
New-Item -ItemType Directory -Force -Path $BackupRoot | Out-Null

$dbOut = Join-Path $BackupRoot "capms_db_${stamp}.dump"
$vaultOut = Join-Path $BackupRoot "capms_vault_${stamp}.zip"

pg_dump -U $PgUser -h localhost -F c -f $dbOut $DatabaseName
Compress-Archive -Path "$VaultPath\*" -DestinationPath $vaultOut -Force

Get-ChildItem $BackupRoot | Where-Object { $_.LastWriteTimeUtc -lt (Get-Date).ToUniversalTime().AddDays(-$RetentionDays) } | Remove-Item -Force
Write-Host "Completed backup: $dbOut and $vaultOut"
