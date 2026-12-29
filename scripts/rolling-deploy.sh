#!/usr/bin/env bash
# Zero-downtime rolling deploy helper for EduCore API & Worker containers
set -euo pipefail
COMPOSE_FILES="-f docker/docker-compose.yml -f docker/docker-compose.staging.yml"
echo "[1/4] Building updated images..."
docker compose $COMPOSE_FILES build api worker web
echo "[2/4] Running idempotent EF Core migrations via educore_owner..."
docker compose $COMPOSE_FILES run --rm migrator
echo "[3/4] Rolling out worker and api..."
docker compose $COMPOSE_FILES up -d --no-deps worker api web
echo "[4/4] Running smoke verification..."
bash scripts/smoke-test.sh http://127.0.0.1:8080
echo "Rolling deploy completed successfully."
