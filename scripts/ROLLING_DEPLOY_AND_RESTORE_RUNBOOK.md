# EduCare — Rolling Deploy & Disaster Recovery Runbook

## Rolling Deploy
1. Confirm clean CI build, tests, and zero high/critical CVEs (`dotnet list EduCare.sln package --vulnerable`, `npm audit --audit-level=high`).
2. Take a verified PostgreSQL backup (`PGHOST=... PGUSER=educare_owner PGDATABASE=educare bash scripts/backup-postgres.sh ./backups`).
3. Run `bash scripts/rolling-deploy.sh` (executes `migrator` under `educare_owner`, rolls out `worker`, `api`, `web`, then verifies `/health/live`, `/health/ready`, and anonymous `/api/v1/auth/me` -> `401`).

## Disaster Recovery / Restore (`NFR-REC-001` RPO <= 15m, `NFR-REC-002` RTO <= 4h)
1. Provision a clean PostgreSQL 17 instance and apply `db/migrations/postgres/V001__foundation_and_rls.sql`.
2. Restore with integrity check: `bash scripts/restore-postgres.sh backups/educare_<ts>.dump educare`.
3. `restore-postgres.sh` automatically verifies SHA-256 and runs `scripts/verify-rls.sql` (confirming `ENABLE + FORCE RLS` + append-only grants + fail-closed read).
4. Verify double-entry journal delta equals `0.0000` (`SELECT COALESCE(SUM(debit_amount)-SUM(credit_amount),0) FROM journal_entry_lines;`).
5. Record measured RTO and sign off drill evidence.
