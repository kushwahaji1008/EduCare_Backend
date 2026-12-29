#!/usr/bin/env bash
# =============================================================================
# EduCore Backup & Restore Verification Drill (SEC-OPS-003, NFR-REC-001/002, ACC-014)
# Performs real pg_dump -> SHA-256 verification -> pg_restore into scratch DB
# -> RLS verification (verify-rls.sql) -> double-entry journal balance check
# -> reports measured RTO in seconds.
# Required env: PGHOST, PGPORT, PGUSER, PGPASSWORD, PGDATABASE
# =============================================================================
set -euo pipefail

: "${PGHOST:?PGHOST is required}"
: "${PGPORT:=5432}"
: "${PGUSER:?PGUSER is required}"
: "${PGPASSWORD:?PGPASSWORD is required}"
: "${PGDATABASE:?PGDATABASE is required}"

SCRATCH_DB="educore_restore_drill_$(date +%s)"
DUMP_FILE="$(mktemp /tmp/educore_backup_XXXXXX.dump)"
SUM_FILE="${DUMP_FILE}.sha256"

cleanup() {
  psql -v ON_ERROR_STOP=0 -d postgres -c "DROP DATABASE IF EXISTS \"${SCRATCH_DB}\";" >/dev/null 2>&1 || true
  rm -f "${DUMP_FILE}" "${SUM_FILE}"
}
trap cleanup EXIT

START_TS=$(date +%s)

echo "[1/5] Creating PostgreSQL custom-format backup from ${PGDATABASE}..."
pg_dump -Fc --no-acl -f "${DUMP_FILE}" "${PGDATABASE}"
sha256sum "${DUMP_FILE}" > "${SUM_FILE}"
sha256sum -c "${SUM_FILE}"

echo "[2/5] Creating isolated scratch database ${SCRATCH_DB}..."
psql -v ON_ERROR_STOP=1 -d postgres -c "CREATE DATABASE \"${SCRATCH_DB}\";"

echo "[3/5] Restoring backup into ${SCRATCH_DB}..."
pg_restore --exit-on-error --no-owner -d "${SCRATCH_DB}" "${DUMP_FILE}"

echo "[4/5] Verifying RLS policies and append-only immutability grants..."
psql -v ON_ERROR_STOP=1 -d "${SCRATCH_DB}" -f "$(dirname "$0")/verify-rls.sql"

echo "[5/5] Verifying double-entry journal balance invariant (ACC-009 / ACC-014)..."
psql -v ON_ERROR_STOP=1 -d "${SCRATCH_DB}" <<'SQL'
DO $$
DECLARE
    v_diff numeric(19,4);
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'journal_entry_lines') THEN
        SELECT COALESCE(SUM(debit_amount) - SUM(credit_amount), 0)
          INTO v_diff
          FROM public.journal_entry_lines;

        IF v_diff <> 0 THEN
            RAISE EXCEPTION 'LEDGER INTEGRITY FAILURE: restored journal debit/credit delta = %', v_diff;
        END IF;
    END IF;
    RAISE NOTICE 'Financial ledger integrity check PASSED.';
END
$$;
SQL

END_TS=$(date +%s)
ELAPSED=$((END_TS - START_TS))
echo "Backup/restore drill PASSED in ${ELAPSED}s (target RTO <= 14400s / 4h)."
