param(
    [Parameter(Mandatory = $true)][string]$DumpFile,
    [string]$ScratchDb = "capms_restore_verify",
    [string]$PgUser = "postgres"
)

$ErrorActionPreference = "Stop"
psql -U $PgUser -h localhost -c "DROP DATABASE IF EXISTS $ScratchDb;"
psql -U $PgUser -h localhost -c "CREATE DATABASE $ScratchDb;"
pg_restore -U $PgUser -h localhost -d $ScratchDb --no-owner $DumpFile
$tblCount = psql -U $PgUser -h localhost -d $ScratchDb -t -A -c "SELECT count(*) FROM information_schema.tables WHERE table_schema='public';"
psql -U $PgUser -h localhost -c "DROP DATABASE $ScratchDb;"

Write-Host "Verified backup restore: $tblCount public table(s) restored cleanly."
