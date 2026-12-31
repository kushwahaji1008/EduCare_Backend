# EduCare — Database Schema Audit

**Engine:** PostgreSQL 17 (`timestamptz` UTC, `numeric(19,4)` money, `snake_case` naming convention).
**ORM:** Entity Framework Core 10 LTS with 15 independent `DbContext` migration histories (`161` RLS-protected tables, `0` unprotected tenant tables verified via `backend/scripts/verify-rls.sql`).

## Multi-Tenant Isolation & Integrity Invariants
1. **Row-Level Security (`SEC-TEN-002`):** Every tenant-owned table enables **AND forces** RLS (`ENABLE ROW LEVEL SECURITY` + `FORCE ROW LEVEL SECURITY`) using fail-closed `NULLIF(current_setting('app.tenant_id', true), '')::uuid`. Control-plane tables requiring platform-wide queries (`tenant_subscriptions`, `subscription_invoices`, `dead_letter_messages`, etc.) additionally permit `OR current_setting('app.platform_scope', true) = 'true'` (`V017`).
2. **Role Separation:**
   - `educare_owner`: schema migrations & catalog seeding only (never used by API/Worker runtime).
   - `educare_app`: `NOSUPERUSER`, `NOCREATEDB`, `NOCREATEROLE`, `NOINHERIT`, `NOBYPASSRLS`.
   - `educare_readonly`: optional reporting role.
3. **Transaction-Local Tenant Context:** `TenantRlsCommandInterceptor` executes `set_config('app.tenant_id', ..., true)` on every EF Core transaction so pooled connections never leak tenant state.
4. **Composite Tenant-Aware FKs (`SEC-TEN-003`):** Alternate keys `(tenant_id, id)` prevent cross-tenant foreign key references across financial, student, academic, exam, LMS, campus, support-ticket, and automation aggregates.
5. **Append-Only Immutability (`SEC-AUD-001`, `SEC-FIN-001`):** `REVOKE UPDATE, DELETE, TRUNCATE FROM educare_app` applied to `audit_logs`, `journal_entries`, `journal_entry_lines`, `fee_ledger_entries`, `payment_allocations`, `ai_tool_invocation_logs`, `subscription_invoice_transactions`, and `platform_partner_commissions`.
6. **Financial Invariants:** Zero `float`/`double` money columns (enforced by `ArchitectureTests`); zero `IsPaid` boolean columns; DB-unique idempotency keys on `payments` and `payment_gateway_events`.
7. **Dedicated 1-DB-per-Tenant Mode (Docker):** `V011` (`tenant_database_routes`) supports routing specific tenants to isolated PostgreSQL databases while keeping all tenants on one shared URI in non-Docker hosts (`MONSTERASP_DEPLOY.md`).
8. **Numbered SQL Migrations (`backend/db/migrations/postgres/`):**
   - `V001`–`V006`: Foundation/RLS, identity/platform, CRM/students/HR/academics, attendance/exams/learning, finance/payroll/campus, notifications/analytics/storage (+ rollbacks).
   - `V007`–`V010`: Registration email OTPs, tenant permission overrides & API keys, `must_change_password`, persisted DataProtection keys.
   - `V011`–`V013`: Tenant database routes, SaaS staff roles, aligned 8 platform roles.
   - `V014`–`V018`: Support tickets/grants/notices/immutable SaaS billing ledger, 18-key `feature_catalog`/`plan_features`/`tenant_feature_overrides`, DevOps flags/sales trials/partners/immutable commissions, platform-scope RLS policies, and Admissions CRM upgrade (`lead_assignment_history`, `admission_status_history`, `admission_communications`, `admission_enrollment_records`, `admission_crm_settings` + `20261230184350_UpgradeAdmissionsCrm`).
