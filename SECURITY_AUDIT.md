# EduCare — Security Audit

Detailed ASVS L2 evidence checklist: [`docs/OWASP_ASVS_L2_CHECKLIST.md`](../docs/OWASP_ASVS_L2_CHECKLIST.md).

## Verified Controls
- **Zero Known Vulnerabilities (prior baseline scans):**
  - NuGet transitive CVE scan (`dotnet list EduCare.sln package --vulnerable --include-transitive`): **0 vulnerabilities**.
  - npm audit (`npm audit --audit-level=high`): **0 vulnerabilities**.
- **BFF Auth, CSRF & Browser Storage:** `HttpOnly`, `SameSite`, `Secure` (outside HTTP dev) cookies + constant-time double-submit `X-CSRF-TOKEN`. Zero auth or refresh tokens in `localStorage`/`sessionStorage` (`localStorage` stores only the non-sensitive `educare-theme` light/dark UI preference).
- **18-Role RBAC & MFA Policy:**
  - **MFA Required (12 roles):** `PlatformSuperAdmin`, `PlatformOpsManager`, `PlatformBilling`, `PlatformSupport`, `PlatformDeveloper`, `PlatformSecurityAuditor`, `TenantOwner`, `TenantAdmin`, `Principal`, `BranchManager`, `Accountant`, `HrManager`.
  - **MFA Optional (6 roles):** `PlatformSales`, `PlatformViewer`, `Receptionist`, `Teacher`, `Parent`, `Student`.
- **Password & MFA Crypto:** PBKDF2-SHA512 (`210,000` iterations, constant-time compare), RFC 6238 TOTP w/ replay protection, SHA-256 hashed opaque tokens/recovery codes, encrypted-at-rest HR bank/IFSC & device secrets.
- **API & Proxy Hardening:**
  - Tiered rate limiters (`global`, `auth`, `uploads`, `exports` returning RFC 9457 `429 RATE_LIMITED`).
  - CSP (`script-src 'self'`), HSTS, `nosniff`, `DENY`, `COOP`, `CORP`, `Cache-Control: no-store`, Kestrel 10 MB payload limit.
  - **BREACH protection verified end-to-end:** compression skipped on `/api/v1/auth/` in both Kestrel and Nginx (`gzip off;`).
  - **Atomic Idempotency Guard:** [`IdempotencyMiddleware.cs`](EduCare.Api/Middleware/IdempotencyMiddleware.cs) enforces Redis `SET NX PX` on state-changing `/api/*` requests carrying `X-Idempotency-Key` (`409 DUPLICATE_REQUEST`).
  - **Support Ticket Privacy:** All 10 tenant roles can raise tickets straight to the SaaS desk; non-admin users see/reply only to their own tickets (`404` otherwise); internal SaaS notes are stripped server-side; diagnostic access grants require ticket linkage + maker-checker approval + expiry + tenant revocation.
- **Financial & Child Safety:** Zero CVV/UPI PIN/banking password fields; HMAC-SHA256 webhook verification; maker-checker separation + step-up auth on refunds, payroll approval, concessions, and bank reveals; safeguarding checks on student-context messaging and pickup gate passes; immutable append-only financial/commission/audit tables.

## Pre-Production Gates
- Re-run `PlatformControlPlaneOpsIntegrationTests` once Docker Desktop is started to verify the newly added `Teacher` → SaaS direct ticket isolation assertion against live PostgreSQL 17 + Redis 7.
- Enable ingress TLS (`SEC-DATA-001`), managed DB/S3 encryption at rest (`SEC-DATA-002`), PITR WAL backups (`NFR-REC-001`), and complete an independent penetration test (`ACC-015`).
