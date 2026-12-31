-- V024: AttendanceService Enhancements (Synced with EF Core Migration 20261230204547_AttendanceServiceEnhancements)

BEGIN;

ALTER TABLE public.attendance_sessions
    ADD COLUMN IF NOT EXISTS academic_session_id uuid NULL,
    ADD COLUMN IF NOT EXISTS scope_type varchar(20) NOT NULL DEFAULT 'section',
    ADD COLUMN IF NOT EXISTS scope_id uuid NULL,
    ADD COLUMN IF NOT EXISTS period_id uuid NULL,
    ADD COLUMN IF NOT EXISTS status varchar(20) NOT NULL DEFAULT 'draft',
    ADD COLUMN IF NOT EXISTS submitted_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

UPDATE public.attendance_sessions
SET status = CASE WHEN is_locked THEN 'locked' ELSE 'draft' END,
    scope_type = CASE WHEN section_id IS NOT NULL THEN 'section' WHEN batch_id IS NOT NULL THEN 'batch' ELSE 'event' END,
    scope_id = COALESCE(section_id, batch_id)
WHERE scope_id IS NULL AND (section_id IS NOT NULL OR batch_id IS NOT NULL);

CREATE INDEX IF NOT EXISTS ix_attendance_sessions_tenant_id_scope_id_status
    ON public.attendance_sessions (tenant_id, scope_id, status);

CREATE UNIQUE INDEX IF NOT EXISTS ux_attendance_sessions_date_scope_period
    ON public.attendance_sessions (
        tenant_id,
        session_date,
        scope_type,
        COALESCE(scope_id, '00000000-0000-0000-0000-000000000000'::uuid),
        COALESCE(period_id, '00000000-0000-0000-0000-000000000000'::uuid));

ALTER TABLE public.student_attendance
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL;

ALTER TABLE public.attendance_corrections
    ADD COLUMN IF NOT EXISTS student_id uuid NULL;

CREATE INDEX IF NOT EXISTS ix_attendance_corrections_tenant_id_student_id
    ON public.attendance_corrections (tenant_id, student_id);

ALTER TABLE public.attendance_devices
    ALTER COLUMN device_code TYPE varchar(80),
    ADD COLUMN IF NOT EXISTS api_key_id uuid NULL,
    ADD COLUMN IF NOT EXISTS api_key_hash varchar(128) NULL,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL;

CREATE INDEX IF NOT EXISTS ix_attendance_devices_api_key_hash
    ON public.attendance_devices (api_key_hash);

ALTER TABLE public.attendance_sync_logs
    ADD COLUMN IF NOT EXISTS error_summary_json jsonb NULL;

-- Existing attendance tables already enforce ENABLE + FORCE ROW LEVEL SECURITY from InitialAttendance.
COMMIT;
