-- Rollback V023: AcademicService Enhancements

BEGIN;

DROP POLICY IF EXISTS syllabus_units_tenant_isolation ON public.syllabus_units;
DROP POLICY IF EXISTS syllabus_units_tenant_isolation_permissive ON public.syllabus_units;
ALTER TABLE IF EXISTS public.syllabus_units NO FORCE ROW LEVEL SECURITY;
ALTER TABLE IF EXISTS public.syllabus_units DISABLE ROW LEVEL SECURITY;
DROP TABLE IF EXISTS public.syllabus_units;

DROP POLICY IF EXISTS substitute_assignments_tenant_isolation ON public.substitute_assignments;
DROP POLICY IF EXISTS substitute_assignments_tenant_isolation_permissive ON public.substitute_assignments;
ALTER TABLE IF EXISTS public.substitute_assignments NO FORCE ROW LEVEL SECURITY;
ALTER TABLE IF EXISTS public.substitute_assignments DISABLE ROW LEVEL SECURITY;
DROP TABLE IF EXISTS public.substitute_assignments;

DROP INDEX IF EXISTS public.ix_teacher_assignments_unique_scope;
DROP INDEX IF EXISTS public.ix_academic_sessions_one_active_per_tenant;

ALTER TABLE public.timetable_entries
    DROP CONSTRAINT IF EXISTS ck_timetable_entries_scope_xor,
    DROP CONSTRAINT IF EXISTS ck_timetable_entries_time_range,
    DROP COLUMN IF EXISTS period_id,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.teacher_assignments
    DROP CONSTRAINT IF EXISTS ck_teacher_assignments_scope_xor,
    DROP CONSTRAINT IF EXISTS ck_teacher_assignments_weekly_periods,
    DROP COLUMN IF EXISTS branch_id,
    DROP COLUMN IF EXISTS academic_session_id,
    DROP COLUMN IF EXISTS weekly_periods,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.subjects
    DROP COLUMN IF EXISTS subject_type,
    DROP COLUMN IF EXISTS description,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.batches
    DROP CONSTRAINT IF EXISTS fk_batches_rooms_tenant_id_room_id,
    DROP CONSTRAINT IF EXISTS ck_batches_capacity_bounds,
    DROP CONSTRAINT IF EXISTS ck_batches_dates,
    DROP COLUMN IF EXISTS enrolled_count,
    DROP COLUMN IF EXISTS room_id,
    DROP COLUMN IF EXISTS status,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.courses
    DROP COLUMN IF EXISTS duration_weeks,
    DROP COLUMN IF EXISTS is_active,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.sections
    DROP CONSTRAINT IF EXISTS fk_sections_rooms_tenant_id_room_id,
    DROP CONSTRAINT IF EXISTS ck_sections_capacity_positive,
    DROP COLUMN IF EXISTS room_id,
    DROP COLUMN IF EXISTS class_teacher_employee_id,
    DROP COLUMN IF EXISTS is_active,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.classes
    DROP COLUMN IF EXISTS is_active,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.timetable_periods
    DROP CONSTRAINT IF EXISTS ck_timetable_periods_time_range,
    DROP COLUMN IF EXISTS is_break,
    DROP COLUMN IF EXISTS is_active,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.rooms
    DROP CONSTRAINT IF EXISTS ck_rooms_capacity_positive,
    DROP COLUMN IF EXISTS room_type,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.academic_sessions
    DROP CONSTRAINT IF EXISTS ck_academic_sessions_dates,
    DROP COLUMN IF EXISTS status,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

COMMIT;
