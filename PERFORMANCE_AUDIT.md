# EduCare — Performance Audit

## Implemented Optimizations
1. **Frontend Bundle Code Splitting:** `React.lazy()` + `Suspense` route-level chunks + manual vendor chunks (`react-vendor`, `query-vendor`, `forms-vendor`, `icons-vendor`) keep the initial entry chunk compact (`index-CDeN9Pjp.js` `91.49 kB` gzip; `SupportPage` `4.24 kB` gzip; ERP feature modules `2.75–20.78 kB` raw).
2. **React Query Client Caching:** Global `staleTime: 30_000` and `gcTime: 5 * 60_000` eliminate redundant refetches when switching tabs or revisiting views.
3. **Redis Hot-Read Caching (`IDistributedCacheService`):**
   - `tenant:{tenantId}:entitlements` (10 min TTL) — invalidated immediately on plan update, subscription change, or tenant feature override.
   - `platform:public-plans` (5 min TTL) & `platform:feature-catalog` (30 min TTL) — invalidated on plan create/update.
   - `platform:active-notices` (60s TTL) — invalidated on notice create/update.
4. **Compression & Reverse Proxy Tuning:**
   - ASP.NET Core Kestrel Brotli + Gzip (`CompressionLevel.Fastest`) enabled for JSON/problem+json while skipping `/api/v1/auth` for BREACH safety.
   - Nginx `upstream educare_api { keepalive 32; }`, `gzip on`, immutable 1-year caching for `/assets/`, and **`gzip off;`** on `location /api/v1/auth/` to keep BREACH protection enforced end-to-end.
5. **Query Hygiene & Indexes:**
   - `PageRequest` clamps page sizes (`<= 100`, `NFR-PERF-004`). Read paths use `AsNoTracking()` and EF Core `QuerySplittingBehavior.SplitQuery` on `PlatformModule` & `IdentityModule`.
   - Tenant-leading composite unique and lookup indexes on all hot access paths (`(tenant_id, invoice_number)`, `(tenant_id, student_id, occurred_at_utc)`, `(tenant_id, session_id, student_id)`, `(tenant_id, idempotency_key)`, `(provider_name, provider_event_id)`).
6. **Duplicate-Submission Prevention (Low Overhead):**
   - React `<Button>` 500ms rapid-click lock + Promise auto-busy state, Blazor `ec-guard.js` 500ms capture-phase lock, client in-flight mutation deduplication, and backend Redis `SET NX PX` lock (`IdempotencyMiddleware`, 15s TTL on `X-Idempotency-Key` → `409 DUPLICATE_REQUEST`).
7. **Async Offloading:** Transactional outbox + dedicated `EduCare.Worker` + queued export jobs (`report_export_jobs`).

## Measured Local Warm End-to-End Latencies (29 December 2026)
Measured from host through Nginx (`127.0.0.1:8080`) / Blazor (`127.0.0.1:5200`) to live Docker API + PostgreSQL 17 + Redis 7 (5 warm runs per endpoint):
| Endpoint | HTTP | Avg | Max |
| :--- | :---: | :---: | :---: |
| `/health/live` (via Nginx) | `200` | `10.22 ms` | `12.67 ms` |
| `/health/ready` (PG + Redis) | `200` | `9.86 ms` | `15.01 ms` |
| `/api/v1/system/info` (live catalog scan + Redis ping) | `200` | `64.19 ms` | `87.79 ms` |
| `/api/v1/subscriptions/plans` (Redis cached, `br`) | `200` | `19.39 ms` | `38.66 ms` |
| `/api/v1/auth/csrf` (uncompressed, BREACH-safe) | `200` | `12.58 ms` | `18.52 ms` |
| Web SPA `/` (Nginx `gzip`) | `200` | `9.29 ms` | `14.52 ms` |
| Blazor Platform Admin `/health/live` | `200` | `17.89 ms` | `40.02 ms` |
| Blazor Platform Admin `/` | `200` | `31.57 ms` | `72.94 ms` |

> **Auth note:** Password login and password changes intentionally remain ~200–700 ms due to OWASP PBKDF2-HMAC-SHA512 (`210,000` iterations).

## Load Test Targets (`scripts/load-test-k6.js` / `Tests/LoadTests/scenarios/educare-1k.js`)
- `NFR-PERF-001`: Read API p95 <= 500 ms.
- `NFR-PERF-002`: Write API p95 <= 800 ms.
- `NFR-PERF-003`: Dashboard summary p95 <= 1,000 ms.
- `NFR-SCALE-001`: 1,000 concurrent active sessions.

> **Action Item:** Execute k6 against a live staging environment and attach measured p95/error-rate evidence prior to production go-live.
