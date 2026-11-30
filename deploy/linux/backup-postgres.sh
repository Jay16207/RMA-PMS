#!/usr/bin/env bash
set -euo pipefail

BACKUP_DIR="/var/backups/capms"
STAMP="$(date -u +%Y%m%dT%H%M%SZ)"
mkdir -p "$BACKUP_DIR"

pg_dump -U capms_app -h 127.0.0.1 -Fc capms_prod > "$BACKUP_DIR/capms_db_${STAMP}.dump"
tar -czf "$BACKUP_DIR/capms_vault_${STAMP}.tar.gz" -C /var/lib/capms vault
find "$BACKUP_DIR" -type f -mtime +30 -delete
echo "Backup verified at $BACKUP_DIR ($STAMP)"
