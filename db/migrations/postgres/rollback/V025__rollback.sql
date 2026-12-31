-- Rollback V025: ExamService Enhancements

BEGIN;

DROP POLICY IF EXISTS omr_import_batches_tenant_isolation ON public.omr_import_batches;
DROP POLICY IF EXISTS omr_import_batches_tenant_isolation_permissive ON public.omr_import_batches;
ALTER TABLE IF EXISTS public.omr_import_batches NO FORCE ROW LEVEL SECURITY;
ALTER TABLE IF EXISTS public.omr_import_batches DISABLE ROW LEVEL SECURITY;
DROP TABLE IF EXISTS public.omr_import_batches;

DROP POLICY IF EXISTS exam_results_summary_tenant_isolation ON public.exam_results_summary;
DROP POLICY IF EXISTS exam_results_summary_tenant_isolation_permissive ON public.exam_results_summary;
ALTER TABLE IF EXISTS public.exam_results_summary NO FORCE ROW LEVEL SECURITY;
ALTER TABLE IF EXISTS public.exam_results_summary DISABLE ROW LEVEL SECURITY;
DROP TABLE IF EXISTS public.exam_results_summary;

DROP INDEX IF EXISTS public.ix_grading_scales_one_default_per_tenant;
DROP INDEX IF EXISTS public.ix_exams_tenant_id_branch_id_status;
DROP INDEX IF EXISTS public.ix_exam_marks_tenant_id_exam_id_student_id;
DROP INDEX IF EXISTS public.ix_result_reevaluation_requests_tenant_id_exam_id_status;

ALTER TABLE public.question_bank_items
    DROP COLUMN IF EXISTS subject_id,
    DROP COLUMN IF EXISTS correct_answer_json,
    DROP COLUMN IF EXISTS attachment_object_key,
    DROP COLUMN IF EXISTS is_active,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.result_reevaluation_requests
    DROP COLUMN IF EXISTS exam_id,
    DROP COLUMN IF EXISTS decision_notes,
    DROP COLUMN IF EXISTS updated_at_utc;

ALTER TABLE public.exam_subjects
    DROP CONSTRAINT IF EXISTS ck_exam_subjects_marks_bounds,
    DROP COLUMN IF EXISTS positive_marks_per_correct,
    DROP COLUMN IF EXISTS negative_marks_per_wrong,
    DROP COLUMN IF EXISTS answer_key_json,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.exams
    DROP COLUMN IF EXISTS academic_session_id,
    DROP COLUMN IF EXISTS scope_type,
    DROP COLUMN IF EXISTS scope_id,
    DROP COLUMN IF EXISTS mode,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

ALTER TABLE public.grading_scales
    DROP COLUMN IF EXISTS is_active,
    DROP COLUMN IF EXISTS created_at_utc,
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by;

COMMIT;
