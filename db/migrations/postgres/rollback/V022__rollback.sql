-- Rollback V022
START TRANSACTION;

DROP TABLE IF EXISTS public.student_import_errors;
DROP TABLE IF EXISTS public.student_import_jobs;
DROP TABLE IF EXISTS public.student_lifecycle_history;
DROP INDEX IF EXISTS public.ix_students_tenant_id_linked_user_id;

ALTER TABLE public.student_notes DROP COLUMN IF EXISTS updated_at_utc;
ALTER TABLE public.students DROP COLUMN IF EXISTS roll_number, DROP COLUMN IF EXISTS photo_object_key;

DELETE FROM public.__ef_migrations_students
WHERE migration_id = '20261230194527_StudentServiceEnhancements';

COMMIT;
