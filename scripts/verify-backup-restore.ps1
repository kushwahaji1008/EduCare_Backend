# =============================================================================
# EduCore Backup & Restore Verification Drill (PowerShell)
# Covers SEC-OPS-003, NFR-REC-001/002, ACC-014
# Required env: PGHOST, PGPORT, PGUSER, PGPASSWORD, PGDATABASE
# =============================================================================
$ErrorActionPreference = "Stop"

foreach ($var in @("PGHOST", "PGUSER", "PGPASSWORD", "PGDATABASE")) {
    if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($var))) {
        throw "Required environment variable '$var' is missing."
    }
}

$scratchDb = "educore_restore_drill_$([DateTimeOffset]::UtcNow.ToUnixTimeSeconds())"
$dumpFile = Join-Path ([System.IO.Path]::GetTempPath()) "$scratchDb.dump"
$sw = [System.Diagnostics.Stopwatch]::StartNew()

try {
    Write-Host "[1/5] Running pg_dump..."
    pg_dump -Fc --no-acl -f $dumpFile $env:PGDATABASE
    $hash = (Get-FileHash -Algorithm SHA256 -Path $dumpFile).Hash
    Write-Host "      SHA-256: $hash"

    Write-Host "[2/5] Creating scratch database $scratchDb..."
    psql -v ON_ERROR_STOP=1 -d postgres -c "CREATE DATABASE `"$scratchDb`";"

    Write-Host "[3/5] Restoring dump into $scratchDb..."
    pg_restore --exit-on-error --no-owner -d $scratchDb $dumpFile

    Write-Host "[4/5] Verifying RLS policies & append-only grants..."
    $rlsSql = Join-Path $PSScriptRoot "verify-rls.sql"
    psql -v ON_ERROR_STOP=1 -d $scratchDb -f $rlsSql

    Write-Host "[5/5] Verifying double-entry journal balance..."
    $checkSql = @"
DO `$`$
DECLARE v_diff numeric(19,4);
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'journal_entry_lines') THEN
        SELECT COALESCE(SUM(debit_amount) - SUM(credit_amount), 0) INTO v_diff FROM public.journal_entry_lines;
        IF v_diff <> 0 THEN
            RAISE EXCEPTION 'LEDGER INTEGRITY FAILURE: debit/credit delta = %', v_diff;
        END IF;
    END IF;
    RAISE NOTICE 'Financial ledger integrity check PASSED.';
END
`$`$;
"@
    $checkSql | psql -v ON_ERROR_STOP=1 -d $scratchDb

    $sw.Stop()
    Write-Host "Backup/restore drill PASSED in $([Math]::Round($sw.Elapsed.TotalSeconds, 2))s (target RTO <= 14400s / 4h)."
}
finally {
    psql -v ON_ERROR_STOP=0 -d postgres -c "DROP DATABASE IF EXISTS `"$scratchDb`";" | Out-Null
    if (Test-Path $dumpFile) { Remove-Item -Force $dumpFile }
}
