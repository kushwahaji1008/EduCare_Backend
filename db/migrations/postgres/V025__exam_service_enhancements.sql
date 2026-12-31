-- V025: ExamService Enhancements (Synced with EF Core Migration 20261230205717_ExamServiceEnhancements)

BEGIN;

ALTER TABLE public.grading_scales
    ADD COLUMN IF NOT EXISTS is_active boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

CREATE UNIQUE INDEX IF NOT EXISTS ix_grading_scales_one_default_per_tenant
    ON public.grading_scales (tenant_id) WHERE is_default = true;

ALTER TABLE public.exams
    ADD COLUMN IF NOT EXISTS academic_session_id uuid NULL,
    ADD COLUMN IF NOT EXISTS scope_type varchar(24) NULL,
    ADD COLUMN IF NOT EXISTS scope_id uuid NULL,
    ADD COLUMN IF NOT EXISTS mode varchar(24) NOT NULL DEFAULT 'Offline',
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

CREATE INDEX IF NOT EXISTS ix_exams_tenant_id_branch_id_status
    ON public.exams (tenant_id, branch_id, status);

ALTER TABLE public.exam_subjects
    ADD COLUMN IF NOT EXISTS positive_marks_per_correct numeric(19,4) NOT NULL DEFAULT 4,
    ADD COLUMN IF NOT EXISTS negative_marks_per_wrong numeric(19,4) NOT NULL DEFAULT 1,
    ADD COLUMN IF NOT EXISTS answer_key_json jsonb NULL,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

ALTER TABLE public.exam_subjects
    DROP CONSTRAINT IF EXISTS ck_exam_subjects_marks_bounds,
    ADD CONSTRAINT ck_exam_subjects_marks_bounds CHECK (max_marks > 0 AND pass_marks >= 0 AND pass_marks <= max_marks);

CREATE INDEX IF NOT EXISTS ix_exam_marks_tenant_id_exam_id_student_id
    ON public.exam_marks (tenant_id, exam_id, student_id);

ALTER TABLE public.result_reevaluation_requests
    ADD COLUMN IF NOT EXISTS exam_id uuid NULL,
    ADD COLUMN IF NOT EXISTS decision_notes varchar(1000) NULL,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL;

CREATE INDEX IF NOT EXISTS ix_result_reevaluation_requests_tenant_id_exam_id_status
    ON public.result_reevaluation_requests (tenant_id, exam_id, status);

ALTER TABLE public.question_bank_items
    ADD COLUMN IF NOT EXISTS subject_id uuid NULL,
    ADD COLUMN IF NOT EXISTS correct_answer_json jsonb NULL,
    ADD COLUMN IF NOT EXISTS attachment_object_key varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS is_active boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

DROP INDEX IF EXISTS public.ix_question_bank_items_tenant_id_subject_code_topic_difficulty;
CREATE INDEX IF NOT EXISTS ix_question_bank_items_tenant_id_subject_code_topic_difficulty
    ON public.question_bank_items (tenant_id, subject_code, topic, difficulty, question_type);

CREATE TABLE IF NOT EXISTS public.exam_results_summary (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    exam_id uuid NOT NULL,
    student_id uuid NOT NULL,
    total_obtained numeric(19,4) NOT NULL,
    total_max numeric(19,4) NOT NULL,
    percentage numeric(19,4) NOT NULL,
    overall_grade varchar(16) NOT NULL,
    grade_point numeric(19,4) NOT NULL,
    is_pass boolean NOT NULL,
    is_absent boolean NOT NULL,
    rank integer NOT NULL,
    percentile numeric(19,4) NOT NULL,
    report_card_object_key varchar(500) NULL,
    computed_at_utc timestamptz NOT NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now(),
    updated_at_utc timestamptz NULL,
    created_by varchar(120) NOT NULL DEFAULT 'system',
    CONSTRAINT fk_exam_results_summary_exams_tenant_id_exam_id FOREIGN KEY (tenant_id, exam_id) REFERENCES public.exams (tenant_id, id) ON DELETE CASCADE
);

CREATE UNIQUE INDEX IF NOT EXISTS ix_exam_results_summary_tenant_id_exam_id_student_id
    ON public.exam_results_summary (tenant_id, exam_id, student_id);
CREATE INDEX IF NOT EXISTS ix_exam_results_summary_tenant_id_exam_id_rank
    ON public.exam_results_summary (tenant_id, exam_id, rank);

CREATE TABLE IF NOT EXISTS public.omr_import_batches (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    exam_id uuid NOT NULL,
    exam_subject_id uuid NOT NULL,
    source_object_key varchar(500) NULL,
    file_name varchar(255) NOT NULL,
    status varchar(24) NOT NULL,
    total_sheets integer NOT NULL,
    valid_sheets integer NOT NULL,
    unmatched_count integer NOT NULL,
    conflict_count integer NOT NULL,
    error_summary_json jsonb NULL,
    imported_by_user_id uuid NOT NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now(),
    updated_at_utc timestamptz NULL,
    created_by varchar(120) NOT NULL DEFAULT 'system',
    CONSTRAINT fk_omr_import_batches_exams_tenant_id_exam_id FOREIGN KEY (tenant_id, exam_id) REFERENCES public.exams (tenant_id, id) ON DELETE RESTRICT
);

CREATE INDEX IF NOT EXISTS ix_omr_import_batches_tenant_id_exam_id_created_at_utc
    ON public.omr_import_batches (tenant_id, exam_id, created_at_utc);

-- FORCE ROW LEVEL SECURITY + app role grants
ALTER TABLE public.exam_results_summary ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.exam_results_summary FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS exam_results_summary_tenant_isolation ON public.exam_results_summary;
DROP POLICY IF EXISTS exam_results_summary_tenant_isolation_permissive ON public.exam_results_summary;
CREATE POLICY exam_results_summary_tenant_isolation ON public.exam_results_summary AS RESTRICTIVE FOR ALL
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
CREATE POLICY exam_results_summary_tenant_isolation_permissive ON public.exam_results_summary AS PERMISSIVE FOR ALL
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

ALTER TABLE public.omr_import_batches ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.omr_import_batches FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS omr_import_batches_tenant_isolation ON public.omr_import_batches;
DROP POLICY IF EXISTS omr_import_batches_tenant_isolation_permissive ON public.omr_import_batches;
CREATE POLICY omr_import_batches_tenant_isolation ON public.omr_import_batches AS RESTRICTIVE FOR ALL
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
CREATE POLICY omr_import_batches_tenant_isolation_permissive ON public.omr_import_batches AS PERMISSIVE FOR ALL
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

DO $$ BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
        GRANT SELECT, INSERT, UPDATE, DELETE ON public.exam_results_summary, public.omr_import_batches TO educare_app;
    END IF;
END $$;

COMMIT;
