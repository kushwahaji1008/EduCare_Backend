-- V003: CrmDbContext + StudentsDbContext + HrDbContext + AcademicsDbContext


-- === Source: crm_up.sql ===
CREATE TABLE IF NOT EXISTS public.__ef_migrations_crm (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_crm PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE TABLE admission_checklist_templates (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        document_type character varying(64) NOT NULL,
        display_name character varying(160) NOT NULL,
        is_required boolean NOT NULL,
        sort_order integer NOT NULL,
        CONSTRAINT pk_admission_checklist_templates PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE TABLE file_scan_results (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        storage_object_key character varying(512) NOT NULL,
        engine_name character varying(64) NOT NULL,
        verdict character varying(32) NOT NULL,
        signature_name character varying(256),
        scanned_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_file_scan_results PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE TABLE lead_sources (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(64) NOT NULL,
        name character varying(120) NOT NULL,
        is_active boolean NOT NULL,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_lead_sources PRIMARY KEY (id),
        CONSTRAINT ak_lead_sources_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE TABLE leads (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid,
        source_id uuid,
        inquiry_number character varying(40) NOT NULL,
        student_name character varying(160) NOT NULL,
        guardian_name character varying(160),
        phone character varying(32) NOT NULL,
        email character varying(256),
        target_program character varying(160),
        capture_channel character varying(32) NOT NULL,
        status character varying(32) NOT NULL,
        priority character varying(16) NOT NULL,
        assigned_counsellor_user_id uuid,
        lost_reason character varying(200),
        next_follow_up_at_utc timestamptz,
        notes character varying(2000),
        created_at_utc timestamptz NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_leads PRIMARY KEY (id),
        CONSTRAINT ak_leads_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_leads_lead_sources_tenant_id_source_id FOREIGN KEY (tenant_id, source_id) REFERENCES lead_sources (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE TABLE admissions (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        lead_id uuid,
        application_number character varying(40) NOT NULL,
        status character varying(32) NOT NULL,
        applicant_first_name character varying(100) NOT NULL,
        applicant_last_name character varying(100) NOT NULL,
        date_of_birth date,
        gender character varying(24),
        applicant_email character varying(256),
        applicant_phone character varying(32),
        academic_session_name character varying(64) NOT NULL,
        target_class_name character varying(80),
        target_section_name character varying(40),
        target_course_name character varying(120),
        target_batch_name character varying(80),
        primary_guardian_name character varying(160) NOT NULL,
        primary_guardian_relationship character varying(32) NOT NULL,
        primary_guardian_phone character varying(32) NOT NULL,
        primary_guardian_email character varying(256),
        enrolled_student_id uuid,
        assigned_admission_number character varying(64),
        decision_remarks character varying(1000),
        created_at_utc timestamptz NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_admissions PRIMARY KEY (id),
        CONSTRAINT ak_admissions_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_admissions_leads_tenant_id_lead_id FOREIGN KEY (tenant_id, lead_id) REFERENCES leads (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE TABLE demo_sessions (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        lead_id uuid NOT NULL,
        branch_id uuid,
        topic character varying(200) NOT NULL,
        faculty_name character varying(160),
        scheduled_at_utc timestamptz NOT NULL,
        status character varying(32) NOT NULL,
        feedback character varying(1000),
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_demo_sessions PRIMARY KEY (id),
        CONSTRAINT fk_demo_sessions_leads_tenant_id_lead_id FOREIGN KEY (tenant_id, lead_id) REFERENCES leads (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE TABLE follow_ups (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        lead_id uuid NOT NULL,
        actor_user_id uuid,
        channel character varying(32) NOT NULL,
        summary character varying(1500) NOT NULL,
        outcome character varying(200),
        scheduled_next_at_utc timestamptz,
        occurred_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_follow_ups PRIMARY KEY (id),
        CONSTRAINT fk_follow_ups_leads_tenant_id_lead_id FOREIGN KEY (tenant_id, lead_id) REFERENCES leads (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE TABLE admission_documents (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        admission_id uuid NOT NULL,
        document_type character varying(64) NOT NULL,
        original_file_name character varying(160) NOT NULL,
        storage_object_key character varying(512) NOT NULL,
        content_type character varying(120) NOT NULL,
        size_bytes bigint NOT NULL,
        sha256checksum character varying(64) NOT NULL,
        scan_status character varying(32) NOT NULL,
        verification_status character varying(32) NOT NULL,
        uploaded_by_user_id uuid NOT NULL,
        uploaded_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_admission_documents PRIMARY KEY (id),
        CONSTRAINT fk_admission_documents_admissions_tenant_id_admission_id FOREIGN KEY (tenant_id, admission_id) REFERENCES admissions (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE TABLE admission_reviews (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        admission_id uuid NOT NULL,
        reviewer_user_id uuid NOT NULL,
        from_status character varying(32) NOT NULL,
        to_status character varying(32) NOT NULL,
        remarks character varying(1000),
        reviewed_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_admission_reviews PRIMARY KEY (id),
        CONSTRAINT fk_admission_reviews_admissions_tenant_id_admission_id FOREIGN KEY (tenant_id, admission_id) REFERENCES admissions (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE UNIQUE INDEX ix_admission_checklist_templates_tenant_id_document_type ON admission_checklist_templates (tenant_id, document_type);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE INDEX ix_admission_documents_tenant_id_admission_id ON admission_documents (tenant_id, admission_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE INDEX ix_admission_reviews_tenant_id_admission_id_reviewed_at_utc ON admission_reviews (tenant_id, admission_id, reviewed_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE UNIQUE INDEX ix_admissions_tenant_id_application_number ON admissions (tenant_id, application_number);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE INDEX ix_admissions_tenant_id_lead_id ON admissions (tenant_id, lead_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE INDEX ix_admissions_tenant_id_status ON admissions (tenant_id, status);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE INDEX ix_demo_sessions_tenant_id_lead_id ON demo_sessions (tenant_id, lead_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE INDEX ix_demo_sessions_tenant_id_scheduled_at_utc ON demo_sessions (tenant_id, scheduled_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE INDEX ix_file_scan_results_tenant_id_storage_object_key ON file_scan_results (tenant_id, storage_object_key);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE INDEX ix_follow_ups_tenant_id_lead_id_occurred_at_utc ON follow_ups (tenant_id, lead_id, occurred_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE UNIQUE INDEX ix_lead_sources_tenant_id_code ON lead_sources (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE UNIQUE INDEX ix_leads_tenant_id_inquiry_number ON leads (tenant_id, inquiry_number);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE INDEX ix_leads_tenant_id_source_id ON leads (tenant_id, source_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    CREATE INDEX ix_leads_tenant_id_status_next_follow_up_at_utc ON leads (tenant_id, status, next_follow_up_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    ALTER TABLE public.lead_sources ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.lead_sources FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS lead_sources_tenant_isolation ON public.lead_sources;
    CREATE POLICY lead_sources_tenant_isolation ON public.lead_sources
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY lead_sources_tenant_isolation_permissive ON public.lead_sources
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    ALTER TABLE public.leads ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.leads FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS leads_tenant_isolation ON public.leads;
    CREATE POLICY leads_tenant_isolation ON public.leads
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY leads_tenant_isolation_permissive ON public.leads
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    ALTER TABLE public.follow_ups ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.follow_ups FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS follow_ups_tenant_isolation ON public.follow_ups;
    CREATE POLICY follow_ups_tenant_isolation ON public.follow_ups
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY follow_ups_tenant_isolation_permissive ON public.follow_ups
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    ALTER TABLE public.demo_sessions ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.demo_sessions FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS demo_sessions_tenant_isolation ON public.demo_sessions;
    CREATE POLICY demo_sessions_tenant_isolation ON public.demo_sessions
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY demo_sessions_tenant_isolation_permissive ON public.demo_sessions
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    ALTER TABLE public.admission_checklist_templates ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.admission_checklist_templates FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS admission_checklist_templates_tenant_isolation ON public.admission_checklist_templates;
    CREATE POLICY admission_checklist_templates_tenant_isolation ON public.admission_checklist_templates
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY admission_checklist_templates_tenant_isolation_permissive ON public.admission_checklist_templates
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    ALTER TABLE public.admissions ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.admissions FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS admissions_tenant_isolation ON public.admissions;
    CREATE POLICY admissions_tenant_isolation ON public.admissions
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY admissions_tenant_isolation_permissive ON public.admissions
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    ALTER TABLE public.admission_documents ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.admission_documents FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS admission_documents_tenant_isolation ON public.admission_documents;
    CREATE POLICY admission_documents_tenant_isolation ON public.admission_documents
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY admission_documents_tenant_isolation_permissive ON public.admission_documents
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    ALTER TABLE public.admission_reviews ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.admission_reviews FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS admission_reviews_tenant_isolation ON public.admission_reviews;
    CREATE POLICY admission_reviews_tenant_isolation ON public.admission_reviews
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY admission_reviews_tenant_isolation_permissive ON public.admission_reviews
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    ALTER TABLE public.file_scan_results ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.file_scan_results FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS file_scan_results_tenant_isolation ON public.file_scan_results;
    CREATE POLICY file_scan_results_tenant_isolation ON public.file_scan_results
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY file_scan_results_tenant_isolation_permissive ON public.file_scan_results
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_crm WHERE "migration_id" = '20261227211612_InitialCrm') THEN
    INSERT INTO public.__ef_migrations_crm (migration_id, product_version)
    VALUES ('20261227211612_InitialCrm', '10.0.16');
    END IF;
END $EF$;
COMMIT;



-- === Source: students_up.sql ===
CREATE TABLE IF NOT EXISTS public.__ef_migrations_students (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_students PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE TABLE guardians (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        linked_user_id uuid,
        full_name character varying(160) NOT NULL,
        phone character varying(32) NOT NULL,
        email character varying(256),
        occupation character varying(120),
        address_line character varying(300),
        created_at_utc timestamptz NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_guardians PRIMARY KEY (id),
        CONSTRAINT ak_guardians_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE TABLE students (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        admission_id uuid,
        linked_user_id uuid,
        admission_number character varying(64) NOT NULL,
        first_name character varying(100) NOT NULL,
        last_name character varying(100) NOT NULL,
        email character varying(256),
        phone character varying(32),
        status character varying(32) NOT NULL,
        enrolled_at_utc timestamptz NOT NULL,
        created_at_utc timestamptz NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_students PRIMARY KEY (id),
        CONSTRAINT ak_students_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE TABLE enrollments (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        student_id uuid NOT NULL,
        academic_session_name character varying(64) NOT NULL,
        class_name character varying(80),
        section_name character varying(40),
        course_name character varying(120),
        batch_name character varying(80),
        roll_number character varying(32),
        is_current boolean NOT NULL,
        start_date_utc timestamptz NOT NULL,
        end_date_utc timestamptz,
        CONSTRAINT pk_enrollments PRIMARY KEY (id),
        CONSTRAINT fk_enrollments_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES students (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE TABLE student_documents (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        student_id uuid NOT NULL,
        document_type character varying(64) NOT NULL,
        original_file_name character varying(160) NOT NULL,
        storage_object_key character varying(512) NOT NULL,
        content_type character varying(120) NOT NULL,
        size_bytes bigint NOT NULL,
        sha256checksum character varying(64) NOT NULL,
        scan_status character varying(32) NOT NULL,
        retention_until_utc timestamptz,
        uploaded_by_user_id uuid NOT NULL,
        uploaded_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_student_documents PRIMARY KEY (id),
        CONSTRAINT fk_student_documents_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES students (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE TABLE student_guardians (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        student_id uuid NOT NULL,
        guardian_id uuid NOT NULL,
        relationship_type character varying(32) NOT NULL,
        is_primary boolean NOT NULL,
        is_active boolean NOT NULL,
        can_view_attendance boolean NOT NULL,
        can_view_fees boolean NOT NULL,
        can_view_results boolean NOT NULL,
        can_receive_notifications boolean NOT NULL,
        is_authorized_pickup boolean NOT NULL,
        linked_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_student_guardians PRIMARY KEY (id),
        CONSTRAINT fk_student_guardians_guardians_tenant_id_guardian_id FOREIGN KEY (tenant_id, guardian_id) REFERENCES guardians (tenant_id, id) ON DELETE CASCADE,
        CONSTRAINT fk_student_guardians_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES students (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE TABLE student_notes (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        student_id uuid NOT NULL,
        category character varying(40) NOT NULL,
        content character varying(2000) NOT NULL,
        is_confidential boolean NOT NULL,
        created_by_user_id uuid NOT NULL,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_student_notes PRIMARY KEY (id),
        CONSTRAINT fk_student_notes_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES students (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE TABLE student_profiles (
        tenant_id uuid NOT NULL,
        student_id uuid NOT NULL,
        date_of_birth date,
        gender character varying(24),
        blood_group character varying(12),
        address_line character varying(300),
        city character varying(100),
        state character varying(100),
        postal_code character varying(16),
        emergency_contact_name character varying(160),
        emergency_contact_phone character varying(32),
        medical_notes character varying(1000),
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_student_profiles PRIMARY KEY (tenant_id, student_id),
        CONSTRAINT fk_student_profiles_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES students (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE TABLE student_transfers (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        student_id uuid NOT NULL,
        transfer_type character varying(40) NOT NULL,
        from_branch_id uuid,
        to_branch_id uuid,
        from_group character varying(160),
        to_group character varying(160),
        reason character varying(1000) NOT NULL,
        actor_user_id uuid NOT NULL,
        effective_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_student_transfers PRIMARY KEY (id),
        CONSTRAINT fk_student_transfers_students_tenant_id_student_id FOREIGN KEY (tenant_id, student_id) REFERENCES students (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE INDEX ix_enrollments_tenant_id_student_id_is_current ON enrollments (tenant_id, student_id, is_current);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE INDEX ix_guardians_tenant_id_linked_user_id ON guardians (tenant_id, linked_user_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE INDEX ix_guardians_tenant_id_phone ON guardians (tenant_id, phone);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE INDEX ix_student_documents_tenant_id_student_id ON student_documents (tenant_id, student_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE INDEX ix_student_guardians_tenant_id_guardian_id ON student_guardians (tenant_id, guardian_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE UNIQUE INDEX ix_student_guardians_tenant_id_student_id_guardian_id ON student_guardians (tenant_id, student_id, guardian_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE INDEX ix_student_notes_tenant_id_student_id_created_at_utc ON student_notes (tenant_id, student_id, created_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE INDEX ix_student_transfers_tenant_id_student_id_effective_at_utc ON student_transfers (tenant_id, student_id, effective_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE UNIQUE INDEX ix_students_tenant_id_admission_number ON students (tenant_id, admission_number);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    CREATE INDEX ix_students_tenant_id_branch_id_status ON students (tenant_id, branch_id, status);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    ALTER TABLE public.students ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.students FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS students_tenant_isolation ON public.students;
    CREATE POLICY students_tenant_isolation ON public.students
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY students_tenant_isolation_permissive ON public.students
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    ALTER TABLE public.student_profiles ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.student_profiles FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS student_profiles_tenant_isolation ON public.student_profiles;
    CREATE POLICY student_profiles_tenant_isolation ON public.student_profiles
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY student_profiles_tenant_isolation_permissive ON public.student_profiles
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    ALTER TABLE public.guardians ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.guardians FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS guardians_tenant_isolation ON public.guardians;
    CREATE POLICY guardians_tenant_isolation ON public.guardians
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY guardians_tenant_isolation_permissive ON public.guardians
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    ALTER TABLE public.student_guardians ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.student_guardians FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS student_guardians_tenant_isolation ON public.student_guardians;
    CREATE POLICY student_guardians_tenant_isolation ON public.student_guardians
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY student_guardians_tenant_isolation_permissive ON public.student_guardians
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    ALTER TABLE public.enrollments ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.enrollments FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS enrollments_tenant_isolation ON public.enrollments;
    CREATE POLICY enrollments_tenant_isolation ON public.enrollments
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY enrollments_tenant_isolation_permissive ON public.enrollments
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    ALTER TABLE public.student_transfers ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.student_transfers FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS student_transfers_tenant_isolation ON public.student_transfers;
    CREATE POLICY student_transfers_tenant_isolation ON public.student_transfers
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY student_transfers_tenant_isolation_permissive ON public.student_transfers
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    ALTER TABLE public.student_notes ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.student_notes FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS student_notes_tenant_isolation ON public.student_notes;
    CREATE POLICY student_notes_tenant_isolation ON public.student_notes
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY student_notes_tenant_isolation_permissive ON public.student_notes
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    ALTER TABLE public.student_documents ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.student_documents FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS student_documents_tenant_isolation ON public.student_documents;
    CREATE POLICY student_documents_tenant_isolation ON public.student_documents
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY student_documents_tenant_isolation_permissive ON public.student_documents
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_students WHERE "migration_id" = '20261227211623_InitialStudents') THEN
    INSERT INTO public.__ef_migrations_students (migration_id, product_version)
    VALUES ('20261227211623_InitialStudents', '10.0.16');
    END IF;
END $EF$;
COMMIT;



-- === Source: hr_up.sql ===
CREATE TABLE IF NOT EXISTS public.__ef_migrations_hr (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_hr PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE TABLE departments (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(120) NOT NULL,
        is_active boolean NOT NULL,
        CONSTRAINT pk_departments PRIMARY KEY (id),
        CONSTRAINT ak_departments_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE TABLE designations (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(120) NOT NULL,
        is_active boolean NOT NULL,
        CONSTRAINT pk_designations PRIMARY KEY (id),
        CONSTRAINT ak_designations_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE TABLE employee_shifts (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        name character varying(100) NOT NULL,
        start_time time without time zone NOT NULL,
        end_time time without time zone NOT NULL,
        grace_minutes integer NOT NULL,
        CONSTRAINT pk_employee_shifts PRIMARY KEY (id),
        CONSTRAINT ak_employee_shifts_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE TABLE leave_types (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(32) NOT NULL,
        name character varying(100) NOT NULL,
        annual_quota_days numeric(19,4) NOT NULL,
        is_paid boolean NOT NULL,
        is_active boolean NOT NULL,
        CONSTRAINT pk_leave_types PRIMARY KEY (id),
        CONSTRAINT ak_leave_types_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE TABLE employees (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        linked_user_id uuid,
        department_id uuid,
        designation_id uuid,
        employee_code character varying(40) NOT NULL,
        full_name character varying(160) NOT NULL,
        email character varying(256) NOT NULL,
        phone character varying(32) NOT NULL,
        is_teacher boolean NOT NULL,
        joining_date date NOT NULL,
        status character varying(32) NOT NULL,
        created_at_utc timestamptz NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_employees PRIMARY KEY (id),
        CONSTRAINT ak_employees_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_employees_departments_tenant_id_department_id FOREIGN KEY (tenant_id, department_id) REFERENCES departments (tenant_id, id) ON DELETE RESTRICT,
        CONSTRAINT fk_employees_designations_tenant_id_designation_id FOREIGN KEY (tenant_id, designation_id) REFERENCES designations (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE TABLE employee_compensation_records (
        tenant_id uuid NOT NULL,
        employee_id uuid NOT NULL,
        currency character varying(3) NOT NULL,
        base_monthly_salary numeric(19,4) NOT NULL,
        encrypted_bank_account_number character varying(1024),
        bank_account_last4 character varying(4),
        encrypted_ifsc_code character varying(1024),
        bank_name character varying(120),
        updated_at_utc timestamptz NOT NULL,
        updated_by_user_id uuid NOT NULL,
        CONSTRAINT pk_employee_compensation_records PRIMARY KEY (tenant_id, employee_id),
        CONSTRAINT fk_employee_compensation_records_employees_tenant_id_employee_ FOREIGN KEY (tenant_id, employee_id) REFERENCES employees (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE TABLE employee_contracts (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        employee_id uuid NOT NULL,
        contract_type character varying(40) NOT NULL,
        start_date date NOT NULL,
        end_date date,
        status character varying(32) NOT NULL,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_employee_contracts PRIMARY KEY (id),
        CONSTRAINT fk_employee_contracts_employees_tenant_id_employee_id FOREIGN KEY (tenant_id, employee_id) REFERENCES employees (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE TABLE employee_documents (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        employee_id uuid NOT NULL,
        document_type character varying(64) NOT NULL,
        original_file_name character varying(160) NOT NULL,
        storage_object_key character varying(512) NOT NULL,
        expires_on date,
        uploaded_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_employee_documents PRIMARY KEY (id),
        CONSTRAINT fk_employee_documents_employees_tenant_id_employee_id FOREIGN KEY (tenant_id, employee_id) REFERENCES employees (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE TABLE employee_leaves (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        employee_id uuid NOT NULL,
        leave_type_id uuid NOT NULL,
        start_date date NOT NULL,
        end_date date NOT NULL,
        total_days numeric(19,4) NOT NULL,
        reason character varying(1000) NOT NULL,
        status character varying(24) NOT NULL,
        approver_user_id uuid,
        approver_remarks character varying(500),
        requested_at_utc timestamptz NOT NULL,
        decided_at_utc timestamptz,
        CONSTRAINT pk_employee_leaves PRIMARY KEY (id),
        CONSTRAINT fk_employee_leaves_employees_tenant_id_employee_id FOREIGN KEY (tenant_id, employee_id) REFERENCES employees (tenant_id, id) ON DELETE CASCADE,
        CONSTRAINT fk_employee_leaves_leave_types_tenant_id_leave_type_id FOREIGN KEY (tenant_id, leave_type_id) REFERENCES leave_types (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE TABLE employee_separations (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        employee_id uuid NOT NULL,
        separation_type character varying(40) NOT NULL,
        last_working_date date NOT NULL,
        reason character varying(1000) NOT NULL,
        status character varying(32) NOT NULL,
        initiated_by_user_id uuid NOT NULL,
        initiated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_employee_separations PRIMARY KEY (id),
        CONSTRAINT fk_employee_separations_employees_tenant_id_employee_id FOREIGN KEY (tenant_id, employee_id) REFERENCES employees (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE TABLE employee_shift_assignments (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        employee_id uuid NOT NULL,
        shift_id uuid NOT NULL,
        effective_from date NOT NULL,
        effective_to date,
        CONSTRAINT pk_employee_shift_assignments PRIMARY KEY (id),
        CONSTRAINT fk_employee_shift_assignments_employee_shifts_tenant_id_shift_ FOREIGN KEY (tenant_id, shift_id) REFERENCES employee_shifts (tenant_id, id) ON DELETE RESTRICT,
        CONSTRAINT fk_employee_shift_assignments_employees_tenant_id_employee_id FOREIGN KEY (tenant_id, employee_id) REFERENCES employees (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE TABLE leave_balances (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        employee_id uuid NOT NULL,
        leave_type_id uuid NOT NULL,
        year integer NOT NULL,
        allocated_days numeric(19,4) NOT NULL,
        used_days numeric(19,4) NOT NULL,
        CONSTRAINT pk_leave_balances PRIMARY KEY (id),
        CONSTRAINT fk_leave_balances_employees_tenant_id_employee_id FOREIGN KEY (tenant_id, employee_id) REFERENCES employees (tenant_id, id) ON DELETE CASCADE,
        CONSTRAINT fk_leave_balances_leave_types_tenant_id_leave_type_id FOREIGN KEY (tenant_id, leave_type_id) REFERENCES leave_types (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE TABLE teacher_profiles (
        tenant_id uuid NOT NULL,
        employee_id uuid NOT NULL,
        qualifications character varying(400),
        subject_specializations character varying(400),
        max_periods_per_day integer NOT NULL,
        CONSTRAINT pk_teacher_profiles PRIMARY KEY (tenant_id, employee_id),
        CONSTRAINT fk_teacher_profiles_employees_tenant_id_employee_id FOREIGN KEY (tenant_id, employee_id) REFERENCES employees (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE UNIQUE INDEX ix_departments_tenant_id_code ON departments (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE UNIQUE INDEX ix_designations_tenant_id_code ON designations (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE INDEX ix_employee_contracts_tenant_id_employee_id ON employee_contracts (tenant_id, employee_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE INDEX ix_employee_documents_tenant_id_employee_id ON employee_documents (tenant_id, employee_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE INDEX ix_employee_documents_tenant_id_expires_on ON employee_documents (tenant_id, expires_on);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE INDEX ix_employee_leaves_tenant_id_employee_id ON employee_leaves (tenant_id, employee_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE INDEX ix_employee_leaves_tenant_id_leave_type_id ON employee_leaves (tenant_id, leave_type_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE INDEX ix_employee_leaves_tenant_id_status_start_date ON employee_leaves (tenant_id, status, start_date);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE INDEX ix_employee_separations_tenant_id_employee_id ON employee_separations (tenant_id, employee_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE INDEX ix_employee_shift_assignments_tenant_id_employee_id_effective_ ON employee_shift_assignments (tenant_id, employee_id, effective_from);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE INDEX ix_employee_shift_assignments_tenant_id_shift_id ON employee_shift_assignments (tenant_id, shift_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE INDEX ix_employees_tenant_id_branch_id_status ON employees (tenant_id, branch_id, status);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE INDEX ix_employees_tenant_id_department_id ON employees (tenant_id, department_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE INDEX ix_employees_tenant_id_designation_id ON employees (tenant_id, designation_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE UNIQUE INDEX ix_employees_tenant_id_employee_code ON employees (tenant_id, employee_code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE UNIQUE INDEX ix_leave_balances_tenant_id_employee_id_leave_type_id_year ON leave_balances (tenant_id, employee_id, leave_type_id, year);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE INDEX ix_leave_balances_tenant_id_leave_type_id ON leave_balances (tenant_id, leave_type_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    CREATE UNIQUE INDEX ix_leave_types_tenant_id_code ON leave_types (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    ALTER TABLE public.departments ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.departments FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS departments_tenant_isolation ON public.departments;
    CREATE POLICY departments_tenant_isolation ON public.departments
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY departments_tenant_isolation_permissive ON public.departments
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    ALTER TABLE public.designations ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.designations FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS designations_tenant_isolation ON public.designations;
    CREATE POLICY designations_tenant_isolation ON public.designations
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY designations_tenant_isolation_permissive ON public.designations
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    ALTER TABLE public.employees ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.employees FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS employees_tenant_isolation ON public.employees;
    CREATE POLICY employees_tenant_isolation ON public.employees
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY employees_tenant_isolation_permissive ON public.employees
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    ALTER TABLE public.teacher_profiles ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.teacher_profiles FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS teacher_profiles_tenant_isolation ON public.teacher_profiles;
    CREATE POLICY teacher_profiles_tenant_isolation ON public.teacher_profiles
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY teacher_profiles_tenant_isolation_permissive ON public.teacher_profiles
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    ALTER TABLE public.employee_contracts ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.employee_contracts FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS employee_contracts_tenant_isolation ON public.employee_contracts;
    CREATE POLICY employee_contracts_tenant_isolation ON public.employee_contracts
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY employee_contracts_tenant_isolation_permissive ON public.employee_contracts
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    ALTER TABLE public.employee_documents ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.employee_documents FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS employee_documents_tenant_isolation ON public.employee_documents;
    CREATE POLICY employee_documents_tenant_isolation ON public.employee_documents
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY employee_documents_tenant_isolation_permissive ON public.employee_documents
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    ALTER TABLE public.employee_compensation_records ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.employee_compensation_records FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS employee_compensation_records_tenant_isolation ON public.employee_compensation_records;
    CREATE POLICY employee_compensation_records_tenant_isolation ON public.employee_compensation_records
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY employee_compensation_records_tenant_isolation_permissive ON public.employee_compensation_records
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    ALTER TABLE public.employee_separations ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.employee_separations FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS employee_separations_tenant_isolation ON public.employee_separations;
    CREATE POLICY employee_separations_tenant_isolation ON public.employee_separations
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY employee_separations_tenant_isolation_permissive ON public.employee_separations
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    ALTER TABLE public.leave_types ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.leave_types FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS leave_types_tenant_isolation ON public.leave_types;
    CREATE POLICY leave_types_tenant_isolation ON public.leave_types
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY leave_types_tenant_isolation_permissive ON public.leave_types
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    ALTER TABLE public.leave_balances ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.leave_balances FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS leave_balances_tenant_isolation ON public.leave_balances;
    CREATE POLICY leave_balances_tenant_isolation ON public.leave_balances
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY leave_balances_tenant_isolation_permissive ON public.leave_balances
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    ALTER TABLE public.employee_leaves ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.employee_leaves FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS employee_leaves_tenant_isolation ON public.employee_leaves;
    CREATE POLICY employee_leaves_tenant_isolation ON public.employee_leaves
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY employee_leaves_tenant_isolation_permissive ON public.employee_leaves
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    ALTER TABLE public.employee_shifts ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.employee_shifts FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS employee_shifts_tenant_isolation ON public.employee_shifts;
    CREATE POLICY employee_shifts_tenant_isolation ON public.employee_shifts
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY employee_shifts_tenant_isolation_permissive ON public.employee_shifts
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    ALTER TABLE public.employee_shift_assignments ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.employee_shift_assignments FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS employee_shift_assignments_tenant_isolation ON public.employee_shift_assignments;
    CREATE POLICY employee_shift_assignments_tenant_isolation ON public.employee_shift_assignments
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY employee_shift_assignments_tenant_isolation_permissive ON public.employee_shift_assignments
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_hr WHERE "migration_id" = '20261227212321_InitialHr') THEN
    INSERT INTO public.__ef_migrations_hr (migration_id, product_version)
    VALUES ('20261227212321_InitialHr', '10.0.16');
    END IF;
END $EF$;
COMMIT;



-- === Source: academics_up.sql ===
CREATE TABLE IF NOT EXISTS public.__ef_migrations_academics (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_academics PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE TABLE academic_sessions (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        name character varying(64) NOT NULL,
        structure_type character varying(24) NOT NULL,
        start_date date NOT NULL,
        end_date date NOT NULL,
        is_current boolean NOT NULL,
        is_active boolean NOT NULL,
        CONSTRAINT pk_academic_sessions PRIMARY KEY (id),
        CONSTRAINT ak_academic_sessions_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE TABLE rooms (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(120) NOT NULL,
        capacity integer NOT NULL,
        is_active boolean NOT NULL,
        CONSTRAINT pk_rooms PRIMARY KEY (id),
        CONSTRAINT ak_rooms_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE TABLE subjects (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(120) NOT NULL,
        is_active boolean NOT NULL,
        CONSTRAINT pk_subjects PRIMARY KEY (id),
        CONSTRAINT ak_subjects_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE TABLE timetable_periods (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        name character varying(80) NOT NULL,
        sort_order integer NOT NULL,
        start_time time without time zone NOT NULL,
        end_time time without time zone NOT NULL,
        CONSTRAINT pk_timetable_periods PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE TABLE classes (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        academic_session_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(120) NOT NULL,
        sort_order integer NOT NULL,
        CONSTRAINT pk_classes PRIMARY KEY (id),
        CONSTRAINT ak_classes_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_classes_academic_sessions_tenant_id_academic_session_id FOREIGN KEY (tenant_id, academic_session_id) REFERENCES academic_sessions (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE TABLE courses (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        academic_session_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(160) NOT NULL,
        description character varying(500),
        CONSTRAINT pk_courses PRIMARY KEY (id),
        CONSTRAINT ak_courses_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_courses_academic_sessions_tenant_id_academic_session_id FOREIGN KEY (tenant_id, academic_session_id) REFERENCES academic_sessions (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE TABLE timetable_entries (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        academic_session_id uuid NOT NULL,
        section_id uuid,
        batch_id uuid,
        subject_id uuid NOT NULL,
        teacher_employee_id uuid NOT NULL,
        room_id uuid,
        is_one_time boolean NOT NULL,
        day_of_week character varying(16),
        specific_date date,
        start_time time without time zone NOT NULL,
        end_time time without time zone NOT NULL,
        status character varying(24) NOT NULL,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_timetable_entries PRIMARY KEY (id),
        CONSTRAINT fk_timetable_entries_academic_sessions_tenant_id_academic_sess FOREIGN KEY (tenant_id, academic_session_id) REFERENCES academic_sessions (tenant_id, id) ON DELETE RESTRICT,
        CONSTRAINT fk_timetable_entries_rooms_tenant_id_room_id FOREIGN KEY (tenant_id, room_id) REFERENCES rooms (tenant_id, id) ON DELETE RESTRICT,
        CONSTRAINT fk_timetable_entries_subjects_tenant_id_subject_id FOREIGN KEY (tenant_id, subject_id) REFERENCES subjects (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE TABLE class_subjects (
        tenant_id uuid NOT NULL,
        class_id uuid NOT NULL,
        subject_id uuid NOT NULL,
        CONSTRAINT pk_class_subjects PRIMARY KEY (tenant_id, class_id, subject_id),
        CONSTRAINT fk_class_subjects_classes_tenant_id_class_id FOREIGN KEY (tenant_id, class_id) REFERENCES classes (tenant_id, id) ON DELETE CASCADE,
        CONSTRAINT fk_class_subjects_subjects_tenant_id_subject_id FOREIGN KEY (tenant_id, subject_id) REFERENCES subjects (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE TABLE sections (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        class_id uuid NOT NULL,
        name character varying(40) NOT NULL,
        capacity integer NOT NULL,
        CONSTRAINT pk_sections PRIMARY KEY (id),
        CONSTRAINT ak_sections_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_sections_classes_tenant_id_class_id FOREIGN KEY (tenant_id, class_id) REFERENCES classes (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE TABLE batches (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        course_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(160) NOT NULL,
        capacity integer NOT NULL,
        start_date date NOT NULL,
        end_date date,
        is_active boolean NOT NULL,
        CONSTRAINT pk_batches PRIMARY KEY (id),
        CONSTRAINT ak_batches_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_batches_courses_tenant_id_course_id FOREIGN KEY (tenant_id, course_id) REFERENCES courses (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE TABLE batch_subjects (
        tenant_id uuid NOT NULL,
        batch_id uuid NOT NULL,
        subject_id uuid NOT NULL,
        CONSTRAINT pk_batch_subjects PRIMARY KEY (tenant_id, batch_id, subject_id),
        CONSTRAINT fk_batch_subjects_batches_tenant_id_batch_id FOREIGN KEY (tenant_id, batch_id) REFERENCES batches (tenant_id, id) ON DELETE CASCADE,
        CONSTRAINT fk_batch_subjects_subjects_tenant_id_subject_id FOREIGN KEY (tenant_id, subject_id) REFERENCES subjects (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE TABLE teacher_assignments (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        teacher_employee_id uuid NOT NULL,
        teacher_user_id uuid,
        section_id uuid,
        batch_id uuid,
        subject_id uuid NOT NULL,
        is_class_teacher boolean NOT NULL,
        assigned_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_teacher_assignments PRIMARY KEY (id),
        CONSTRAINT fk_teacher_assignments_batches_tenant_id_batch_id FOREIGN KEY (tenant_id, batch_id) REFERENCES batches (tenant_id, id) ON DELETE CASCADE,
        CONSTRAINT fk_teacher_assignments_sections_tenant_id_section_id FOREIGN KEY (tenant_id, section_id) REFERENCES sections (tenant_id, id) ON DELETE CASCADE,
        CONSTRAINT fk_teacher_assignments_subjects_tenant_id_subject_id FOREIGN KEY (tenant_id, subject_id) REFERENCES subjects (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE UNIQUE INDEX ix_academic_sessions_tenant_id_name_structure_type ON academic_sessions (tenant_id, name, structure_type);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE INDEX ix_batch_subjects_tenant_id_subject_id ON batch_subjects (tenant_id, subject_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE UNIQUE INDEX ix_batches_tenant_id_course_id_code ON batches (tenant_id, course_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE INDEX ix_class_subjects_tenant_id_subject_id ON class_subjects (tenant_id, subject_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE UNIQUE INDEX ix_classes_tenant_id_academic_session_id_code ON classes (tenant_id, academic_session_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE UNIQUE INDEX ix_courses_tenant_id_academic_session_id_code ON courses (tenant_id, academic_session_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE UNIQUE INDEX ix_rooms_tenant_id_branch_id_code ON rooms (tenant_id, branch_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE UNIQUE INDEX ix_sections_tenant_id_class_id_name ON sections (tenant_id, class_id, name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE UNIQUE INDEX ix_subjects_tenant_id_code ON subjects (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE INDEX ix_teacher_assignments_tenant_id_batch_id ON teacher_assignments (tenant_id, batch_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE INDEX ix_teacher_assignments_tenant_id_section_id ON teacher_assignments (tenant_id, section_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE INDEX ix_teacher_assignments_tenant_id_subject_id ON teacher_assignments (tenant_id, subject_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE INDEX ix_teacher_assignments_tenant_id_teacher_employee_id ON teacher_assignments (tenant_id, teacher_employee_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE INDEX ix_teacher_assignments_tenant_id_teacher_user_id ON teacher_assignments (tenant_id, teacher_user_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE INDEX ix_timetable_entries_tenant_id_academic_session_id_status ON timetable_entries (tenant_id, academic_session_id, status);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE INDEX ix_timetable_entries_tenant_id_room_id ON timetable_entries (tenant_id, room_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE INDEX ix_timetable_entries_tenant_id_subject_id ON timetable_entries (tenant_id, subject_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE INDEX ix_timetable_entries_tenant_id_teacher_employee_id ON timetable_entries (tenant_id, teacher_employee_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    CREATE INDEX ix_timetable_periods_tenant_id_branch_id_sort_order ON timetable_periods (tenant_id, branch_id, sort_order);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    ALTER TABLE public.academic_sessions ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.academic_sessions FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS academic_sessions_tenant_isolation ON public.academic_sessions;
    CREATE POLICY academic_sessions_tenant_isolation ON public.academic_sessions
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY academic_sessions_tenant_isolation_permissive ON public.academic_sessions
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    ALTER TABLE public.classes ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.classes FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS classes_tenant_isolation ON public.classes;
    CREATE POLICY classes_tenant_isolation ON public.classes
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY classes_tenant_isolation_permissive ON public.classes
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    ALTER TABLE public.sections ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.sections FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS sections_tenant_isolation ON public.sections;
    CREATE POLICY sections_tenant_isolation ON public.sections
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY sections_tenant_isolation_permissive ON public.sections
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    ALTER TABLE public.courses ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.courses FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS courses_tenant_isolation ON public.courses;
    CREATE POLICY courses_tenant_isolation ON public.courses
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY courses_tenant_isolation_permissive ON public.courses
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    ALTER TABLE public.batches ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.batches FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS batches_tenant_isolation ON public.batches;
    CREATE POLICY batches_tenant_isolation ON public.batches
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY batches_tenant_isolation_permissive ON public.batches
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    ALTER TABLE public.subjects ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.subjects FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS subjects_tenant_isolation ON public.subjects;
    CREATE POLICY subjects_tenant_isolation ON public.subjects
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY subjects_tenant_isolation_permissive ON public.subjects
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    ALTER TABLE public.class_subjects ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.class_subjects FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS class_subjects_tenant_isolation ON public.class_subjects;
    CREATE POLICY class_subjects_tenant_isolation ON public.class_subjects
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY class_subjects_tenant_isolation_permissive ON public.class_subjects
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    ALTER TABLE public.batch_subjects ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.batch_subjects FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS batch_subjects_tenant_isolation ON public.batch_subjects;
    CREATE POLICY batch_subjects_tenant_isolation ON public.batch_subjects
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY batch_subjects_tenant_isolation_permissive ON public.batch_subjects
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    ALTER TABLE public.teacher_assignments ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.teacher_assignments FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS teacher_assignments_tenant_isolation ON public.teacher_assignments;
    CREATE POLICY teacher_assignments_tenant_isolation ON public.teacher_assignments
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY teacher_assignments_tenant_isolation_permissive ON public.teacher_assignments
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    ALTER TABLE public.rooms ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.rooms FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS rooms_tenant_isolation ON public.rooms;
    CREATE POLICY rooms_tenant_isolation ON public.rooms
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY rooms_tenant_isolation_permissive ON public.rooms
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    ALTER TABLE public.timetable_periods ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.timetable_periods FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS timetable_periods_tenant_isolation ON public.timetable_periods;
    CREATE POLICY timetable_periods_tenant_isolation ON public.timetable_periods
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY timetable_periods_tenant_isolation_permissive ON public.timetable_periods
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    ALTER TABLE public.timetable_entries ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.timetable_entries FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS timetable_entries_tenant_isolation ON public.timetable_entries;
    CREATE POLICY timetable_entries_tenant_isolation ON public.timetable_entries
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY timetable_entries_tenant_isolation_permissive ON public.timetable_entries
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_academics WHERE "migration_id" = '20261227212333_InitialAcademics') THEN
    INSERT INTO public.__ef_migrations_academics (migration_id, product_version)
    VALUES ('20261227212333_InitialAcademics', '10.0.16');
    END IF;
END $EF$;
COMMIT;


