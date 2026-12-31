-- Rollback V028: HrService Enhancements

BEGIN;

DROP POLICY IF EXISTS hr_data_access_logs_tenant_isolation ON public.hr_data_access_logs;
DROP POLICY IF EXISTS hr_data_access_logs_tenant_isolation_permissive ON public.hr_data_access_logs;
ALTER TABLE IF EXISTS public.hr_data_access_logs NO FORCE ROW LEVEL SECURITY;
ALTER TABLE IF EXISTS public.hr_data_access_logs DISABLE ROW LEVEL SECURITY;
DROP TABLE IF EXISTS public.hr_data_access_logs;

DROP INDEX IF EXISTS public.ix_employee_leaves_tenant_id_employee_id_start_date_end_date;
CREATE INDEX IF NOT EXISTS ix_employee_leaves_tenant_id_employee_id
    ON public.employee_leaves (tenant_id, employee_id);

ALTER TABLE public.employee_leaves
    DROP CONSTRAINT IF EXISTS ck_employee_leaves_total_positive,
    DROP COLUMN IF EXISTS is_half_day,
    DROP COLUMN IF EXISTS half_day_session,
    DROP COLUMN IF EXISTS supporting_document_key,
    DROP COLUMN IF EXISTS cancelled_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    ALTER COLUMN total_days TYPE numeric(19,4);

ALTER TABLE public.leave_balances
    DROP CONSTRAINT IF EXISTS ck_leave_balances_non_negative,
    DROP COLUMN IF EXISTS carry_forward_days,
    DROP COLUMN IF EXISTS pending_days,
    DROP COLUMN IF EXISTS updated_at_utc,
    ALTER COLUMN allocated_days TYPE numeric(19,4),
    ALTER COLUMN used_days TYPE numeric(19,4);

ALTER TABLE public.leave_types
    DROP COLUMN IF EXISTS carry_forward_limit_days,
    DROP COLUMN IF EXISTS description,
    DROP COLUMN IF EXISTS created_at_utc,
    ALTER COLUMN annual_quota_days TYPE numeric(19,4);

ALTER TABLE public.employee_shift_assignments
    DROP COLUMN IF EXISTS assigned_by_user_id,
    DROP COLUMN IF EXISTS created_at_utc;

ALTER TABLE public.employee_shifts
    DROP COLUMN IF EXISTS branch_id,
    DROP COLUMN IF EXISTS is_overnight,
    DROP COLUMN IF EXISTS is_active,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc;

ALTER TABLE public.employee_separations
    DROP COLUMN IF EXISTS notes;

ALTER TABLE public.employee_compensation_records
    DROP COLUMN IF EXISTS account_holder_name,
    DROP COLUMN IF EXISTS ifsc_last4,
    DROP COLUMN IF EXISTS encrypted_pan,
    DROP COLUMN IF EXISTS pan_last4;

ALTER TABLE public.employee_documents
    DROP COLUMN IF EXISTS storage_file_id,
    DROP COLUMN IF EXISTS notes,
    DROP COLUMN IF EXISTS uploaded_by_user_id;

ALTER TABLE public.employees
    DROP COLUMN IF EXISTS reporting_manager_id,
    DROP COLUMN IF EXISTS gender,
    DROP COLUMN IF EXISTS date_of_birth,
    DROP COLUMN IF EXISTS address,
    DROP COLUMN IF EXISTS emergency_contact_name,
    DROP COLUMN IF EXISTS emergency_contact_phone,
    DROP COLUMN IF EXISTS photo_object_key,
    DROP COLUMN IF EXISTS qualifications_json,
    DROP COLUMN IF EXISTS employment_type,
    DROP COLUMN IF EXISTS last_working_date,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.designations
    DROP COLUMN IF EXISTS is_teaching,
    DROP COLUMN IF EXISTS description,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.departments
    DROP COLUMN IF EXISTS branch_id,
    DROP COLUMN IF EXISTS head_employee_id,
    DROP COLUMN IF EXISTS description,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

COMMIT;
