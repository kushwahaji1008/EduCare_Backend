#!/usr/bin/env bash
set -euo pipefail
BASE_URL="${1:-http://127.0.0.1:8080}"
echo "Checking liveness..."
curl -fsS "${BASE_URL}/health/live" | grep -q "healthy"
echo "Checking readiness (PostgreSQL + Redis)..."
curl -fsS "${BASE_URL}/health/ready" | grep -q "healthy"
echo "Checking anonymous /auth/me returns 401..."
STATUS="$(curl -s -o /dev/null -w "%{http_code}" "${BASE_URL}/api/v1/auth/me")"
if [[ "$STATUS" != "401" ]]; then
  echo "Expected 401 on anonymous /api/v1/auth/me, got ${STATUS}" >&2
  exit 1
fi
echo "EduCare smoke test PASSED."
