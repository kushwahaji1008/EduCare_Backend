-- Rollback V024: AttendanceService Enhancements

BEGIN;

DROP INDEX IF EXISTS public.ux_attendance_sessions_date_scope_period;
DROP INDEX IF EXISTS public.ix_attendance_sessions_tenant_id_scope_id_status;
DROP INDEX IF EXISTS public.ix_attendance_corrections_tenant_id_student_id;
DROP INDEX IF EXISTS public.ix_attendance_devices_api_key_hash;

ALTER TABLE public.attendance_sync_logs
    DROP COLUMN IF EXISTS error_summary_json;

ALTER TABLE public.attendance_devices
    DROP COLUMN IF EXISTS api_key_id,
    DROP COLUMN IF EXISTS api_key_hash,
    DROP COLUMN IF EXISTS updated_at_utc;

ALTER TABLE public.attendance_corrections
    DROP COLUMN IF EXISTS student_id;

ALTER TABLE public.student_attendance
    DROP COLUMN IF EXISTS updated_at_utc;

ALTER TABLE public.attendance_sessions
    DROP COLUMN IF EXISTS academic_session_id,
    DROP COLUMN IF EXISTS scope_type,
    DROP COLUMN IF EXISTS scope_id,
    DROP COLUMN IF EXISTS period_id,
    DROP COLUMN IF EXISTS status,
    DROP COLUMN IF EXISTS submitted_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

COMMIT;
