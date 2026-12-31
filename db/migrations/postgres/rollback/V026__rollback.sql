-- Rollback V026: LearningService Enhancements

BEGIN;

DROP POLICY IF EXISTS doubt_messages_tenant_isolation ON public.doubt_messages;
DROP POLICY IF EXISTS doubt_messages_tenant_isolation_permissive ON public.doubt_messages;
ALTER TABLE IF EXISTS public.doubt_messages NO FORCE ROW LEVEL SECURITY;
ALTER TABLE IF EXISTS public.doubt_messages DISABLE ROW LEVEL SECURITY;
DROP TABLE IF EXISTS public.doubt_messages;

ALTER TABLE public.doubt_tickets
    DROP CONSTRAINT IF EXISTS ak_doubt_tickets_tenant_id,
    DROP COLUMN IF EXISTS subject_id,
    DROP COLUMN IF EXISTS lms_lesson_id,
    DROP COLUMN IF EXISTS title,
    DROP COLUMN IF EXISTS resolved_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

DROP INDEX IF EXISTS public.ix_assignments_tenant_id_status;
ALTER TABLE public.assignments
    DROP COLUMN IF EXISTS subject_id,
    DROP COLUMN IF EXISTS scope_type,
    DROP COLUMN IF EXISTS scope_id,
    DROP COLUMN IF EXISTS attachment_object_key,
    DROP COLUMN IF EXISTS allow_late_submission,
    DROP COLUMN IF EXISTS status,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.assignment_submissions
    DROP COLUMN IF EXISTS is_late,
    DROP COLUMN IF EXISTS version_number,
    DROP COLUMN IF EXISTS previous_submission_json,
    DROP COLUMN IF EXISTS updated_at_utc;

ALTER TABLE public.lms_lessons
    DROP COLUMN IF EXISTS is_published,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.lms_modules
    DROP COLUMN IF EXISTS is_published,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

DROP INDEX IF EXISTS public.ix_lms_courses_tenant_id_status_is_published;
ALTER TABLE public.lms_courses
    DROP COLUMN IF EXISTS branch_id,
    DROP COLUMN IF EXISTS academic_session_id,
    DROP COLUMN IF EXISTS subject_id,
    DROP COLUMN IF EXISTS scope_type,
    DROP COLUMN IF EXISTS scope_id,
    DROP COLUMN IF EXISTS cover_image_object_key,
    DROP COLUMN IF EXISTS status,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

COMMIT;
