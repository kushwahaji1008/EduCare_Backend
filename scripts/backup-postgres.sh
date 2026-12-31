#!/usr/bin/env bash
set -euo pipefail
: "${PGHOST:?PGHOST is required}"
: "${PGUSER:?PGUSER is required}"
: "${PGPASSWORD:?PGPASSWORD is required}"
: "${PGDATABASE:?PGDATABASE is required}"
OUT_DIR="${1:-./backups}"
mkdir -p "$OUT_DIR"
STAMP="$(date -u +%Y%m%dT%H%M%SZ)"
OUT_FILE="${OUT_DIR}/educare_${STAMP}.dump"
pg_dump -Fc --no-acl -f "$OUT_FILE" "$PGDATABASE"
sha256sum "$OUT_FILE" > "${OUT_FILE}.sha256"
echo "Backup created: ${OUT_FILE}"
