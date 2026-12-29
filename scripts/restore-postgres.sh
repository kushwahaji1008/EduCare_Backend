#!/usr/bin/env bash
set -euo pipefail
DUMP_FILE="${1:?Usage: restore-postgres.sh <dump-file> <target-db>}"
TARGET_DB="${2:?Usage: restore-postgres.sh <dump-file> <target-db>}"
if [[ -f "${DUMP_FILE}.sha256" ]]; then
  sha256sum -c "${DUMP_FILE}.sha256"
fi
pg_restore --exit-on-error --no-owner -d "$TARGET_DB" "$DUMP_FILE"
psql -v ON_ERROR_STOP=1 -d "$TARGET_DB" -f "$(dirname "$0")/verify-rls.sql"
echo "Restore & RLS verification PASSED for ${TARGET_DB}."
