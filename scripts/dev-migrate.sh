#!/usr/bin/env bash
set -euo pipefail

if [[ -z "${ConnectionStrings__Migrations:-}" ]]; then
  echo "ERROR: Set ConnectionStrings__Migrations (using educare_owner role) before running dev-migrate.sh." >&2
  exit 1
fi

echo "Applying EF Core 10 FoundationDbContext migrations via EduCare.Api --migrate..."
dotnet run --project backend/src/Host/EduCare.Api/EduCare.Api.csproj --no-launch-profile -- --migrate
echo "Migrations completed. Run scripts/verify-rls.sql against your database to assert RLS posture."
