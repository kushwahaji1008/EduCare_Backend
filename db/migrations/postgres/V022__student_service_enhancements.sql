-- V022: StudentService lifecycle history, CSV bulk import jobs/errors (FORCE RLS), and profile columns.
START TRANSACTION;

ALTER TABLE public.students
    ADD COLUMN IF NOT EXISTS photo_object_key character varying(512),
    ADD COLUMN IF NOT EXISTS roll_number character varying(32);

CREATE INDEX IF NOT EXISTS ix_students_tenant_id_linked_user_id
    ON public.students (tenant_id, linked_user_id);

ALTER TABLE public.student_notes
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz;

CREATE TABLE IF NOT EXISTS public.student_lifecycle_history (
    id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    student_id uuid NOT NULL,
    previous_status character varying(32) NOT NULL,
    new_status character varying(32) NOT NULL,
    reason character varying(1000) NOT NULL,
    effective_at_utc timestamptz NOT NULL,
    performed_by_user_id uuid NOT NULL,
    correlation_id character varying(128) NOT NULL,
    created_at_utc timestamptz NOT NULL,
    CONSTRAINT pk_student_lifecycle_history PRIMARY KEY (id),
    CONSTRAINT fk_student_lifecycle_history_students_tenant_id_student_id
        FOREIGN KEY (tenant_id, student_id) REFERENCES public.students (tenant_id, id) ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS ix_student_lifecycle_history_tenant_id_student_id_created_at_u
    ON public.student_lifecycle_history (tenant_id, student_id, created_at_utc);

CREATE TABLE IF NOT EXISTS public.student_import_jobs (
    id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    branch_id uuid NOT NULL,
    file_name character varying(255) NOT NULL,
    status character varying(32) NOT NULL,
    total_rows integer NOT NULL,
    valid_rows integer NOT NULL,
    invalid_rows integer NOT NULL,
    imported_rows integer NOT NULL,
    failed_rows integer NOT NULL,
    staged_rows_json jsonb,
    created_by_user_id uuid NOT NULL,
    created_at_utc timestamptz NOT NULL,
    completed_at_utc timestamptz,
    CONSTRAINT pk_student_import_jobs PRIMARY KEY (id)
);
CREATE INDEX IF NOT EXISTS ix_student_import_jobs_tenant_id_created_at_utc
    ON public.student_import_jobs (tenant_id, created_at_utc);

CREATE TABLE IF NOT EXISTS public.student_import_errors (
    id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    import_job_id uuid NOT NULL,
    row_number integer NOT NULL,
    column_name character varying(80) NOT NULL,
    error_code character varying(64) NOT NULL,
    error_message character varying(500) NOT NULL,
    created_at_utc timestamptz NOT NULL,
    CONSTRAINT pk_student_import_errors PRIMARY KEY (id)
);
CREATE INDEX IF NOT EXISTS ix_student_import_errors_tenant_id_import_job_id_row_number
    ON public.student_import_errors (tenant_id, import_job_id, row_number);

ALTER TABLE public.student_lifecycle_history ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.student_lifecycle_history FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_policy ON public.student_lifecycle_history;
CREATE POLICY tenant_isolation_policy ON public.student_lifecycle_history
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

ALTER TABLE public.student_import_jobs ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.student_import_jobs FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_policy ON public.student_import_jobs;
CREATE POLICY tenant_isolation_policy ON public.student_import_jobs
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

ALTER TABLE public.student_import_errors ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.student_import_errors FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_policy ON public.student_import_errors;
CREATE POLICY tenant_isolation_policy ON public.student_import_errors
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
        GRANT SELECT, INSERT, UPDATE, DELETE ON public.student_lifecycle_history TO educare_app;
        GRANT SELECT, INSERT, UPDATE, DELETE ON public.student_import_jobs TO educare_app;
        GRANT SELECT, INSERT, UPDATE, DELETE ON public.student_import_errors TO educare_app;
    END IF;
END $$;

DO $$ BEGIN
    IF to_regclass('public.__ef_migrations_students') IS NOT NULL THEN
        INSERT INTO public.__ef_migrations_students (migration_id, product_version)
        VALUES ('20261230194527_StudentServiceEnhancements', '10.0.16')
        ON CONFLICT (migration_id) DO NOTHING;
    END IF;
END $$;

COMMIT;
