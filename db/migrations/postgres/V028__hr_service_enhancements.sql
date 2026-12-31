-- V028: HrService Enhancements (Synced with EF Core Migration 20261231033754_HrServiceEnhancements)

BEGIN;

ALTER TABLE public.departments
    ADD COLUMN IF NOT EXISTS branch_id uuid NULL,
    ADD COLUMN IF NOT EXISTS head_employee_id uuid NULL,
    ADD COLUMN IF NOT EXISTS description varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

ALTER TABLE public.designations
    ADD COLUMN IF NOT EXISTS is_teaching boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS description varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

ALTER TABLE public.employees
    ADD COLUMN IF NOT EXISTS reporting_manager_id uuid NULL,
    ADD COLUMN IF NOT EXISTS gender varchar(24) NULL,
    ADD COLUMN IF NOT EXISTS date_of_birth date NULL,
    ADD COLUMN IF NOT EXISTS address varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS emergency_contact_name varchar(120) NULL,
    ADD COLUMN IF NOT EXISTS emergency_contact_phone varchar(32) NULL,
    ADD COLUMN IF NOT EXISTS photo_object_key varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS qualifications_json jsonb NULL,
    ADD COLUMN IF NOT EXISTS employment_type varchar(24) NOT NULL DEFAULT 'FullTime',
    ADD COLUMN IF NOT EXISTS last_working_date date NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

ALTER TABLE public.employee_documents
    ADD COLUMN IF NOT EXISTS storage_file_id uuid NULL,
    ADD COLUMN IF NOT EXISTS notes varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS uploaded_by_user_id uuid NULL;

ALTER TABLE public.employee_compensation_records
    ADD COLUMN IF NOT EXISTS account_holder_name varchar(160) NULL,
    ADD COLUMN IF NOT EXISTS ifsc_last4 varchar(4) NULL,
    ADD COLUMN IF NOT EXISTS encrypted_pan varchar(1024) NULL,
    ADD COLUMN IF NOT EXISTS pan_last4 varchar(4) NULL;

ALTER TABLE public.employee_separations
    ADD COLUMN IF NOT EXISTS notes varchar(1000) NULL;

ALTER TABLE public.employee_shifts
    ADD COLUMN IF NOT EXISTS branch_id uuid NULL,
    ADD COLUMN IF NOT EXISTS is_overnight boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS is_active boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL;

ALTER TABLE public.employee_shift_assignments
    ADD COLUMN IF NOT EXISTS assigned_by_user_id uuid NULL,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now();

ALTER TABLE public.leave_types
    ALTER COLUMN annual_quota_days TYPE numeric(6,2),
    ADD COLUMN IF NOT EXISTS carry_forward_limit_days numeric(6,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS description varchar(400) NULL,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now();

ALTER TABLE public.leave_balances
    ALTER COLUMN allocated_days TYPE numeric(6,2),
    ALTER COLUMN used_days TYPE numeric(6,2),
    ADD COLUMN IF NOT EXISTS carry_forward_days numeric(6,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS pending_days numeric(6,2) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL;

ALTER TABLE public.leave_balances
    DROP CONSTRAINT IF EXISTS ck_leave_balances_non_negative,
    ADD CONSTRAINT ck_leave_balances_non_negative CHECK (allocated_days >= 0 AND used_days >= 0 AND pending_days >= 0);

ALTER TABLE public.employee_leaves
    ALTER COLUMN total_days TYPE numeric(6,2),
    ADD COLUMN IF NOT EXISTS is_half_day boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS half_day_session varchar(20) NULL,
    ADD COLUMN IF NOT EXISTS supporting_document_key varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS cancelled_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL;

ALTER TABLE public.employee_leaves
    DROP CONSTRAINT IF EXISTS ck_employee_leaves_total_positive,
    ADD CONSTRAINT ck_employee_leaves_total_positive CHECK (total_days > 0);

DROP INDEX IF EXISTS public.ix_employee_leaves_tenant_id_employee_id;
CREATE INDEX IF NOT EXISTS ix_employee_leaves_tenant_id_employee_id_start_date_end_date
    ON public.employee_leaves (tenant_id, employee_id, start_date, end_date);

CREATE TABLE IF NOT EXISTS public.hr_data_access_logs (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    actor_user_id uuid NOT NULL,
    employee_id uuid NOT NULL,
    action varchar(80) NOT NULL,
    ip_address varchar(64) NULL,
    correlation_id varchar(128) NULL,
    occurred_at_utc timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS ix_hr_data_access_logs_tenant_id_employee_id_occurred_at_utc
    ON public.hr_data_access_logs (tenant_id, employee_id, occurred_at_utc);

-- FORCE ROW LEVEL SECURITY + append-only grant on hr_data_access_logs
ALTER TABLE public.hr_data_access_logs ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.hr_data_access_logs FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS hr_data_access_logs_tenant_isolation ON public.hr_data_access_logs;
DROP POLICY IF EXISTS hr_data_access_logs_tenant_isolation_permissive ON public.hr_data_access_logs;
CREATE POLICY hr_data_access_logs_tenant_isolation ON public.hr_data_access_logs AS RESTRICTIVE FOR ALL
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
CREATE POLICY hr_data_access_logs_tenant_isolation_permissive ON public.hr_data_access_logs AS PERMISSIVE FOR ALL
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

DO $$ BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
        REVOKE UPDATE, DELETE, TRUNCATE ON public.hr_data_access_logs FROM educare_app;
        GRANT SELECT, INSERT ON public.hr_data_access_logs TO educare_app;
    END IF;
END $$;

COMMIT;
