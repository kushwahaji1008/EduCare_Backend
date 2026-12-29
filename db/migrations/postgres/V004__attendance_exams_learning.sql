-- V004: AttendanceDbContext + ExamDbContext + LearningDbContext


-- === Source: attendance_up.sql ===
CREATE TABLE IF NOT EXISTS public.__ef_migrations_attendance (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_attendance PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    CREATE TABLE attendance_devices (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        device_code character varying(64) NOT NULL,
        device_type character varying(24) NOT NULL,
        label character varying(120) NOT NULL,
        encrypted_shared_secret character varying(1024) NOT NULL,
        is_active boolean NOT NULL,
        last_sync_at_utc timestamptz,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_attendance_devices PRIMARY KEY (id),
        CONSTRAINT ak_attendance_devices_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    CREATE TABLE attendance_policies (
        tenant_id uuid NOT NULL,
        shortage_threshold_percent numeric(19,4) NOT NULL,
        correction_window_days integer NOT NULL,
        late_present_weight numeric(19,4) NOT NULL,
        half_day_present_weight numeric(19,4) NOT NULL,
        count_excused_as_present boolean NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_attendance_policies PRIMARY KEY (tenant_id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    CREATE TABLE attendance_sessions (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        session_type character varying(24) NOT NULL,
        session_date date NOT NULL,
        section_id uuid,
        batch_id uuid,
        timetable_entry_id uuid,
        event_name character varying(160),
        created_by_user_id uuid NOT NULL,
        is_locked boolean NOT NULL,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_attendance_sessions PRIMARY KEY (id),
        CONSTRAINT ak_attendance_sessions_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    CREATE TABLE employee_attendance (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        employee_id uuid NOT NULL,
        work_date date NOT NULL,
        checked_in_at_utc timestamptz,
        checked_out_at_utc timestamptz,
        late_minutes integer NOT NULL,
        early_leave_minutes integer NOT NULL,
        is_on_approved_leave boolean NOT NULL,
        status character varying(24) NOT NULL,
        source character varying(24) NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_employee_attendance PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    CREATE TABLE attendance_sync_logs (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        device_id uuid NOT NULL,
        received_count integer NOT NULL,
        accepted_count integer NOT NULL,
        duplicate_count integer NOT NULL,
        rejected_count integer NOT NULL,
        status character varying(32) NOT NULL,
        error_summary character varying(1000),
        synced_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_attendance_sync_logs PRIMARY KEY (id),
        CONSTRAINT fk_attendance_sync_logs_attendance_devices_tenant_id_device_id FOREIGN KEY (tenant_id, device_id) REFERENCES attendance_devices (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    CREATE TABLE student_attendance (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        attendance_session_id uuid NOT NULL,
        student_id uuid NOT NULL,
        status character varying(24) NOT NULL,
        remarks character varying(500),
        marked_by_user_id uuid NOT NULL,
        source character varying(24) NOT NULL,
        marked_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_student_attendance PRIMARY KEY (id),
        CONSTRAINT ak_student_attendance_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_student_attendance_attendance_sessions_tenant_id_attendance FOREIGN KEY (tenant_id, attendance_session_id) REFERENCES attendance_sessions (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    CREATE TABLE attendance_corrections (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        student_attendance_id uuid NOT NULL,
        requested_by_user_id uuid NOT NULL,
        before_status character varying(24) NOT NULL,
        after_status character varying(24) NOT NULL,
        before_remarks character varying(500),
        after_remarks character varying(500),
        reason character varying(1000) NOT NULL,
        status character varying(24) NOT NULL,
        approver_user_id uuid,
        approver_remarks character varying(500),
        requested_at_utc timestamptz NOT NULL,
        decided_at_utc timestamptz,
        CONSTRAINT pk_attendance_corrections PRIMARY KEY (id),
        CONSTRAINT fk_attendance_corrections_student_attendance_tenant_id_student FOREIGN KEY (tenant_id, student_attendance_id) REFERENCES student_attendance (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    CREATE INDEX ix_attendance_corrections_tenant_id_status ON attendance_corrections (tenant_id, status);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    CREATE INDEX ix_attendance_corrections_tenant_id_student_attendance_id ON attendance_corrections (tenant_id, student_attendance_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    CREATE UNIQUE INDEX ix_attendance_devices_tenant_id_device_code ON attendance_devices (tenant_id, device_code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    CREATE INDEX ix_attendance_sessions_tenant_id_session_date_branch_id ON attendance_sessions (tenant_id, session_date, branch_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    CREATE INDEX ix_attendance_sync_logs_tenant_id_device_id_synced_at_utc ON attendance_sync_logs (tenant_id, device_id, synced_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    CREATE UNIQUE INDEX ix_employee_attendance_tenant_id_employee_id_work_date ON employee_attendance (tenant_id, employee_id, work_date);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    CREATE INDEX ix_student_attendance_tenant_id_student_id ON student_attendance (tenant_id, student_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    CREATE UNIQUE INDEX ux_student_attendance_session_student ON student_attendance (tenant_id, attendance_session_id, student_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    ALTER TABLE public.attendance_policies ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.attendance_policies FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS attendance_policies_tenant_isolation ON public.attendance_policies;
    CREATE POLICY attendance_policies_tenant_isolation ON public.attendance_policies
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY attendance_policies_tenant_isolation_permissive ON public.attendance_policies
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    ALTER TABLE public.attendance_sessions ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.attendance_sessions FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS attendance_sessions_tenant_isolation ON public.attendance_sessions;
    CREATE POLICY attendance_sessions_tenant_isolation ON public.attendance_sessions
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY attendance_sessions_tenant_isolation_permissive ON public.attendance_sessions
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    ALTER TABLE public.student_attendance ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.student_attendance FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS student_attendance_tenant_isolation ON public.student_attendance;
    CREATE POLICY student_attendance_tenant_isolation ON public.student_attendance
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY student_attendance_tenant_isolation_permissive ON public.student_attendance
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    ALTER TABLE public.attendance_corrections ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.attendance_corrections FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS attendance_corrections_tenant_isolation ON public.attendance_corrections;
    CREATE POLICY attendance_corrections_tenant_isolation ON public.attendance_corrections
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY attendance_corrections_tenant_isolation_permissive ON public.attendance_corrections
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    ALTER TABLE public.employee_attendance ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.employee_attendance FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS employee_attendance_tenant_isolation ON public.employee_attendance;
    CREATE POLICY employee_attendance_tenant_isolation ON public.employee_attendance
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY employee_attendance_tenant_isolation_permissive ON public.employee_attendance
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    ALTER TABLE public.attendance_devices ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.attendance_devices FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS attendance_devices_tenant_isolation ON public.attendance_devices;
    CREATE POLICY attendance_devices_tenant_isolation ON public.attendance_devices
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY attendance_devices_tenant_isolation_permissive ON public.attendance_devices
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    ALTER TABLE public.attendance_sync_logs ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.attendance_sync_logs FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS attendance_sync_logs_tenant_isolation ON public.attendance_sync_logs;
    CREATE POLICY attendance_sync_logs_tenant_isolation ON public.attendance_sync_logs
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY attendance_sync_logs_tenant_isolation_permissive ON public.attendance_sync_logs
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_attendance WHERE "migration_id" = '20261227212903_InitialAttendance') THEN
    INSERT INTO public.__ef_migrations_attendance (migration_id, product_version)
    VALUES ('20261227212903_InitialAttendance', '10.0.16');
    END IF;
END $EF$;
COMMIT;



-- === Source: exam_up.sql ===
CREATE TABLE IF NOT EXISTS public.__ef_migrations_exam (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_exam PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE TABLE exams (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        test_series_id uuid,
        grading_scale_id uuid,
        code character varying(40) NOT NULL,
        title character varying(200) NOT NULL,
        exam_type character varying(32) NOT NULL,
        academic_session_name character varying(64) NOT NULL,
        status character varying(24) NOT NULL,
        created_by_user_id uuid NOT NULL,
        approved_by_user_id uuid,
        created_at_utc timestamptz NOT NULL,
        approved_at_utc timestamptz,
        published_at_utc timestamptz,
        CONSTRAINT pk_exams PRIMARY KEY (id),
        CONSTRAINT ak_exams_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE TABLE grading_scales (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(120) NOT NULL,
        is_default boolean NOT NULL,
        CONSTRAINT pk_grading_scales PRIMARY KEY (id),
        CONSTRAINT ak_grading_scales_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE TABLE question_bank_items (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        subject_code character varying(40) NOT NULL,
        topic character varying(120) NOT NULL,
        tags_csv character varying(300) NOT NULL,
        difficulty character varying(16) NOT NULL,
        question_type character varying(24) NOT NULL,
        prompt character varying(4000) NOT NULL,
        options_json jsonb,
        correct_answer_hash character varying(128) NOT NULL,
        default_marks numeric(19,4) NOT NULL,
        negative_marks numeric(19,4) NOT NULL,
        created_by_user_id uuid NOT NULL,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_question_bank_items PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE TABLE test_blueprints (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        name character varying(160) NOT NULL,
        subject_code character varying(40) NOT NULL,
        total_questions integer NOT NULL,
        total_marks numeric(19,4) NOT NULL,
        rules_json jsonb NOT NULL,
        CONSTRAINT pk_test_blueprints PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE TABLE test_series (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(160) NOT NULL,
        target_course_or_batch_id uuid,
        is_active boolean NOT NULL,
        CONSTRAINT pk_test_series PRIMARY KEY (id),
        CONSTRAINT ak_test_series_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE TABLE exam_roster_entries (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        exam_id uuid NOT NULL,
        student_id uuid NOT NULL,
        roll_number character varying(40) NOT NULL,
        CONSTRAINT pk_exam_roster_entries PRIMARY KEY (id),
        CONSTRAINT fk_exam_roster_entries_exams_tenant_id_exam_id FOREIGN KEY (tenant_id, exam_id) REFERENCES exams (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE TABLE exam_subjects (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        exam_id uuid NOT NULL,
        subject_id uuid NOT NULL,
        subject_name character varying(120) NOT NULL,
        max_marks numeric(19,4) NOT NULL,
        pass_marks numeric(19,4) NOT NULL,
        scheduled_start_utc timestamptz,
        duration_minutes integer NOT NULL,
        CONSTRAINT pk_exam_subjects PRIMARY KEY (id),
        CONSTRAINT ak_exam_subjects_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_exam_subjects_exams_tenant_id_exam_id FOREIGN KEY (tenant_id, exam_id) REFERENCES exams (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE TABLE online_test_attempts (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        exam_id uuid NOT NULL,
        student_id uuid NOT NULL,
        status character varying(24) NOT NULL,
        answers_json jsonb NOT NULL,
        computed_score numeric(19,4),
        started_at_utc timestamptz NOT NULL,
        submitted_at_utc timestamptz,
        CONSTRAINT pk_online_test_attempts PRIMARY KEY (id),
        CONSTRAINT fk_online_test_attempts_exams_tenant_id_exam_id FOREIGN KEY (tenant_id, exam_id) REFERENCES exams (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE TABLE grade_bands (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        grading_scale_id uuid NOT NULL,
        grade_letter character varying(12) NOT NULL,
        min_percentage numeric(19,4) NOT NULL,
        max_percentage numeric(19,4) NOT NULL,
        grade_point numeric(19,4) NOT NULL,
        is_pass boolean NOT NULL,
        CONSTRAINT pk_grade_bands PRIMARY KEY (id),
        CONSTRAINT fk_grade_bands_grading_scales_tenant_id_grading_scale_id FOREIGN KEY (tenant_id, grading_scale_id) REFERENCES grading_scales (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE TABLE exam_marks (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        exam_id uuid NOT NULL,
        exam_subject_id uuid NOT NULL,
        student_id uuid NOT NULL,
        marks_obtained numeric(19,4),
        is_absent boolean NOT NULL,
        source character varying(24) NOT NULL,
        remarks character varying(500),
        entered_by_user_id uuid NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_exam_marks PRIMARY KEY (id),
        CONSTRAINT ak_exam_marks_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_exam_marks_exam_subjects_tenant_id_exam_subject_id FOREIGN KEY (tenant_id, exam_subject_id) REFERENCES exam_subjects (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE TABLE result_reevaluation_requests (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        exam_mark_id uuid NOT NULL,
        student_id uuid NOT NULL,
        previous_marks numeric(19,4) NOT NULL,
        revised_marks numeric(19,4),
        reason character varying(1000) NOT NULL,
        status character varying(24) NOT NULL,
        requested_by_user_id uuid NOT NULL,
        reviewed_by_user_id uuid,
        requested_at_utc timestamptz NOT NULL,
        decided_at_utc timestamptz,
        CONSTRAINT pk_result_reevaluation_requests PRIMARY KEY (id),
        CONSTRAINT fk_result_reevaluation_requests_exam_marks_tenant_id_exam_mark FOREIGN KEY (tenant_id, exam_mark_id) REFERENCES exam_marks (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE UNIQUE INDEX ix_exam_marks_tenant_id_exam_subject_id_student_id ON exam_marks (tenant_id, exam_subject_id, student_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE UNIQUE INDEX ix_exam_roster_entries_tenant_id_exam_id_student_id ON exam_roster_entries (tenant_id, exam_id, student_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE UNIQUE INDEX ix_exam_subjects_tenant_id_exam_id_subject_id ON exam_subjects (tenant_id, exam_id, subject_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE UNIQUE INDEX ix_exams_tenant_id_code ON exams (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE INDEX ix_grade_bands_tenant_id_grading_scale_id ON grade_bands (tenant_id, grading_scale_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE UNIQUE INDEX ix_grading_scales_tenant_id_code ON grading_scales (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE UNIQUE INDEX ix_online_test_attempts_tenant_id_exam_id_student_id ON online_test_attempts (tenant_id, exam_id, student_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE INDEX ix_question_bank_items_tenant_id_subject_code_topic_difficulty ON question_bank_items (tenant_id, subject_code, topic, difficulty);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE INDEX ix_result_reevaluation_requests_tenant_id_exam_mark_id ON result_reevaluation_requests (tenant_id, exam_mark_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    CREATE UNIQUE INDEX ix_test_series_tenant_id_code ON test_series (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    ALTER TABLE public.grading_scales ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.grading_scales FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS grading_scales_tenant_isolation ON public.grading_scales;
    CREATE POLICY grading_scales_tenant_isolation ON public.grading_scales
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY grading_scales_tenant_isolation_permissive ON public.grading_scales
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    ALTER TABLE public.grade_bands ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.grade_bands FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS grade_bands_tenant_isolation ON public.grade_bands;
    CREATE POLICY grade_bands_tenant_isolation ON public.grade_bands
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY grade_bands_tenant_isolation_permissive ON public.grade_bands
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    ALTER TABLE public.test_series ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.test_series FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS test_series_tenant_isolation ON public.test_series;
    CREATE POLICY test_series_tenant_isolation ON public.test_series
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY test_series_tenant_isolation_permissive ON public.test_series
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    ALTER TABLE public.exams ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.exams FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS exams_tenant_isolation ON public.exams;
    CREATE POLICY exams_tenant_isolation ON public.exams
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY exams_tenant_isolation_permissive ON public.exams
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    ALTER TABLE public.exam_subjects ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.exam_subjects FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS exam_subjects_tenant_isolation ON public.exam_subjects;
    CREATE POLICY exam_subjects_tenant_isolation ON public.exam_subjects
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY exam_subjects_tenant_isolation_permissive ON public.exam_subjects
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    ALTER TABLE public.exam_roster_entries ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.exam_roster_entries FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS exam_roster_entries_tenant_isolation ON public.exam_roster_entries;
    CREATE POLICY exam_roster_entries_tenant_isolation ON public.exam_roster_entries
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY exam_roster_entries_tenant_isolation_permissive ON public.exam_roster_entries
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    ALTER TABLE public.exam_marks ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.exam_marks FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS exam_marks_tenant_isolation ON public.exam_marks;
    CREATE POLICY exam_marks_tenant_isolation ON public.exam_marks
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY exam_marks_tenant_isolation_permissive ON public.exam_marks
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    ALTER TABLE public.result_reevaluation_requests ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.result_reevaluation_requests FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS result_reevaluation_requests_tenant_isolation ON public.result_reevaluation_requests;
    CREATE POLICY result_reevaluation_requests_tenant_isolation ON public.result_reevaluation_requests
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY result_reevaluation_requests_tenant_isolation_permissive ON public.result_reevaluation_requests
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    ALTER TABLE public.question_bank_items ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.question_bank_items FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS question_bank_items_tenant_isolation ON public.question_bank_items;
    CREATE POLICY question_bank_items_tenant_isolation ON public.question_bank_items
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY question_bank_items_tenant_isolation_permissive ON public.question_bank_items
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    ALTER TABLE public.test_blueprints ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.test_blueprints FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS test_blueprints_tenant_isolation ON public.test_blueprints;
    CREATE POLICY test_blueprints_tenant_isolation ON public.test_blueprints
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY test_blueprints_tenant_isolation_permissive ON public.test_blueprints
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    ALTER TABLE public.online_test_attempts ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.online_test_attempts FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS online_test_attempts_tenant_isolation ON public.online_test_attempts;
    CREATE POLICY online_test_attempts_tenant_isolation ON public.online_test_attempts
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY online_test_attempts_tenant_isolation_permissive ON public.online_test_attempts
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_exam WHERE "migration_id" = '20261227225000_InitialExam') THEN
    INSERT INTO public.__ef_migrations_exam (migration_id, product_version)
    VALUES ('20261227225000_InitialExam', '10.0.16');
    END IF;
END $EF$;
COMMIT;



-- === Source: learning_up.sql ===
CREATE TABLE IF NOT EXISTS public.__ef_migrations_learning (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_learning PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE assignments (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        lms_course_id uuid,
        title character varying(200) NOT NULL,
        instructions character varying(4000) NOT NULL,
        max_marks numeric(19,4) NOT NULL,
        due_at_utc timestamptz NOT NULL,
        created_by_user_id uuid NOT NULL,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_assignments PRIMARY KEY (id),
        CONSTRAINT ak_assignments_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE coaching_batch_profiles (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        academic_batch_id uuid,
        batch_code character varying(40) NOT NULL,
        batch_name character varying(160) NOT NULL,
        max_capacity integer NOT NULL,
        enrolled_count integer NOT NULL,
        CONSTRAINT pk_coaching_batch_profiles PRIMARY KEY (id),
        CONSTRAINT ak_coaching_batch_profiles_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE doubt_tickets (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        student_id uuid NOT NULL,
        subject_topic character varying(160) NOT NULL,
        question_text character varying(4000) NOT NULL,
        mentor_answer character varying(4000),
        assigned_mentor_user_id uuid,
        status character varying(24) NOT NULL,
        created_at_utc timestamptz NOT NULL,
        answered_at_utc timestamptz,
        CONSTRAINT pk_doubt_tickets PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE lms_courses (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        title character varying(200) NOT NULL,
        description character varying(2000),
        target_program character varying(120),
        is_published boolean NOT NULL,
        created_by_user_id uuid NOT NULL,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_lms_courses PRIMARY KEY (id),
        CONSTRAINT ak_lms_courses_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE ptm_bookings (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        teacher_user_id uuid NOT NULL,
        student_id uuid NOT NULL,
        guardian_user_id uuid NOT NULL,
        slot_start_utc timestamptz NOT NULL,
        duration_minutes integer NOT NULL,
        status character varying(24) NOT NULL,
        notes character varying(1000),
        CONSTRAINT pk_ptm_bookings PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE school_activities (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        school_house_id uuid,
        title character varying(160) NOT NULL,
        category character varying(32) NOT NULL,
        scheduled_date date NOT NULL,
        CONSTRAINT pk_school_activities PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE school_diary_entries (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid NOT NULL,
        target_class_section character varying(80) NOT NULL,
        entry_date date NOT NULL,
        summary character varying(2000) NOT NULL,
        author_user_id uuid NOT NULL,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_school_diary_entries PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE school_houses (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        name character varying(80) NOT NULL,
        color_hex character varying(16) NOT NULL,
        points integer NOT NULL,
        CONSTRAINT pk_school_houses PRIMARY KEY (id),
        CONSTRAINT ak_school_houses_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE student_certificates (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        student_id uuid NOT NULL,
        certificate_type character varying(32) NOT NULL,
        certificate_number character varying(64) NOT NULL,
        issued_by_user_id uuid NOT NULL,
        issued_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_student_certificates PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE student_promotion_records (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        student_id uuid NOT NULL,
        from_session_class character varying(120) NOT NULL,
        to_session_class character varying(120) NOT NULL,
        outcome character varying(24) NOT NULL,
        decided_by_user_id uuid NOT NULL,
        decided_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_student_promotion_records PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE assignment_submissions (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        assignment_id uuid NOT NULL,
        student_id uuid NOT NULL,
        text_response character varying(8000),
        attachment_object_key character varying(500),
        status character varying(24) NOT NULL,
        marks_awarded numeric(19,4),
        feedback character varying(2000),
        submitted_at_utc timestamptz NOT NULL,
        graded_at_utc timestamptz,
        graded_by_user_id uuid,
        CONSTRAINT pk_assignment_submissions PRIMARY KEY (id),
        CONSTRAINT fk_assignment_submissions_assignments_tenant_id_assignment_id FOREIGN KEY (tenant_id, assignment_id) REFERENCES assignments (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE batch_transfer_records (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        student_id uuid NOT NULL,
        from_batch_profile_id uuid NOT NULL,
        to_batch_profile_id uuid NOT NULL,
        reason character varying(500) NOT NULL,
        approved_by_user_id uuid NOT NULL,
        transferred_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_batch_transfer_records PRIMARY KEY (id),
        CONSTRAINT fk_batch_transfer_records_coaching_batch_profiles_tenant_id_fr FOREIGN KEY (tenant_id, from_batch_profile_id) REFERENCES coaching_batch_profiles (tenant_id, id) ON DELETE RESTRICT,
        CONSTRAINT fk_batch_transfer_records_coaching_batch_profiles_tenant_id_to FOREIGN KEY (tenant_id, to_batch_profile_id) REFERENCES coaching_batch_profiles (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE trial_class_bookings (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        coaching_batch_profile_id uuid NOT NULL,
        lead_id uuid,
        prospect_name character varying(160) NOT NULL,
        scheduled_at_utc timestamptz NOT NULL,
        status character varying(24) NOT NULL,
        CONSTRAINT pk_trial_class_bookings PRIMARY KEY (id),
        CONSTRAINT fk_trial_class_bookings_coaching_batch_profiles_tenant_id_coac FOREIGN KEY (tenant_id, coaching_batch_profile_id) REFERENCES coaching_batch_profiles (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE lms_modules (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        lms_course_id uuid NOT NULL,
        title character varying(200) NOT NULL,
        sort_order integer NOT NULL,
        CONSTRAINT pk_lms_modules PRIMARY KEY (id),
        CONSTRAINT ak_lms_modules_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_lms_modules_lms_courses_tenant_id_lms_course_id FOREIGN KEY (tenant_id, lms_course_id) REFERENCES lms_courses (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE lms_lessons (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        lms_module_id uuid NOT NULL,
        title character varying(200) NOT NULL,
        content_type character varying(24) NOT NULL,
        content_body character varying(8000),
        approved_video_url character varying(1000),
        material_object_key character varying(500),
        sort_order integer NOT NULL,
        duration_minutes integer,
        CONSTRAINT pk_lms_lessons PRIMARY KEY (id),
        CONSTRAINT ak_lms_lessons_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_lms_lessons_lms_modules_tenant_id_lms_module_id FOREIGN KEY (tenant_id, lms_module_id) REFERENCES lms_modules (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE TABLE lesson_completions (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        lms_lesson_id uuid NOT NULL,
        student_id uuid NOT NULL,
        completed_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_lesson_completions PRIMARY KEY (id),
        CONSTRAINT fk_lesson_completions_lms_lessons_tenant_id_lms_lesson_id FOREIGN KEY (tenant_id, lms_lesson_id) REFERENCES lms_lessons (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE UNIQUE INDEX ix_assignment_submissions_tenant_id_assignment_id_student_id ON assignment_submissions (tenant_id, assignment_id, student_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE INDEX ix_assignments_tenant_id_due_at_utc ON assignments (tenant_id, due_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE INDEX ix_batch_transfer_records_tenant_id_from_batch_profile_id ON batch_transfer_records (tenant_id, from_batch_profile_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE INDEX ix_batch_transfer_records_tenant_id_to_batch_profile_id ON batch_transfer_records (tenant_id, to_batch_profile_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE UNIQUE INDEX ix_coaching_batch_profiles_tenant_id_batch_code ON coaching_batch_profiles (tenant_id, batch_code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE INDEX ix_doubt_tickets_tenant_id_status_created_at_utc ON doubt_tickets (tenant_id, status, created_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE UNIQUE INDEX ix_lesson_completions_tenant_id_lms_lesson_id_student_id ON lesson_completions (tenant_id, lms_lesson_id, student_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE UNIQUE INDEX ix_lms_courses_tenant_id_code ON lms_courses (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE INDEX ix_lms_lessons_tenant_id_lms_module_id ON lms_lessons (tenant_id, lms_module_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE INDEX ix_lms_modules_tenant_id_lms_course_id ON lms_modules (tenant_id, lms_course_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE UNIQUE INDEX ix_ptm_bookings_tenant_id_teacher_user_id_slot_start_utc ON ptm_bookings (tenant_id, teacher_user_id, slot_start_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE INDEX ix_school_diary_entries_tenant_id_entry_date ON school_diary_entries (tenant_id, entry_date);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE UNIQUE INDEX ix_school_houses_tenant_id_name ON school_houses (tenant_id, name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE UNIQUE INDEX ix_student_certificates_tenant_id_certificate_number ON student_certificates (tenant_id, certificate_number);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE INDEX ix_student_promotion_records_tenant_id_student_id_decided_at_u ON student_promotion_records (tenant_id, student_id, decided_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    CREATE INDEX ix_trial_class_bookings_tenant_id_coaching_batch_profile_id ON trial_class_bookings (tenant_id, coaching_batch_profile_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.lms_courses ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.lms_courses FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS lms_courses_tenant_isolation ON public.lms_courses;
    CREATE POLICY lms_courses_tenant_isolation ON public.lms_courses
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY lms_courses_tenant_isolation_permissive ON public.lms_courses
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.lms_modules ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.lms_modules FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS lms_modules_tenant_isolation ON public.lms_modules;
    CREATE POLICY lms_modules_tenant_isolation ON public.lms_modules
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY lms_modules_tenant_isolation_permissive ON public.lms_modules
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.lms_lessons ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.lms_lessons FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS lms_lessons_tenant_isolation ON public.lms_lessons;
    CREATE POLICY lms_lessons_tenant_isolation ON public.lms_lessons
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY lms_lessons_tenant_isolation_permissive ON public.lms_lessons
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.lesson_completions ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.lesson_completions FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS lesson_completions_tenant_isolation ON public.lesson_completions;
    CREATE POLICY lesson_completions_tenant_isolation ON public.lesson_completions
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY lesson_completions_tenant_isolation_permissive ON public.lesson_completions
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.assignments ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.assignments FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS assignments_tenant_isolation ON public.assignments;
    CREATE POLICY assignments_tenant_isolation ON public.assignments
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY assignments_tenant_isolation_permissive ON public.assignments
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.assignment_submissions ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.assignment_submissions FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS assignment_submissions_tenant_isolation ON public.assignment_submissions;
    CREATE POLICY assignment_submissions_tenant_isolation ON public.assignment_submissions
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY assignment_submissions_tenant_isolation_permissive ON public.assignment_submissions
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.doubt_tickets ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.doubt_tickets FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS doubt_tickets_tenant_isolation ON public.doubt_tickets;
    CREATE POLICY doubt_tickets_tenant_isolation ON public.doubt_tickets
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY doubt_tickets_tenant_isolation_permissive ON public.doubt_tickets
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.coaching_batch_profiles ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.coaching_batch_profiles FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS coaching_batch_profiles_tenant_isolation ON public.coaching_batch_profiles;
    CREATE POLICY coaching_batch_profiles_tenant_isolation ON public.coaching_batch_profiles
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY coaching_batch_profiles_tenant_isolation_permissive ON public.coaching_batch_profiles
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.trial_class_bookings ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.trial_class_bookings FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS trial_class_bookings_tenant_isolation ON public.trial_class_bookings;
    CREATE POLICY trial_class_bookings_tenant_isolation ON public.trial_class_bookings
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY trial_class_bookings_tenant_isolation_permissive ON public.trial_class_bookings
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.batch_transfer_records ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.batch_transfer_records FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS batch_transfer_records_tenant_isolation ON public.batch_transfer_records;
    CREATE POLICY batch_transfer_records_tenant_isolation ON public.batch_transfer_records
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY batch_transfer_records_tenant_isolation_permissive ON public.batch_transfer_records
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.school_houses ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.school_houses FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS school_houses_tenant_isolation ON public.school_houses;
    CREATE POLICY school_houses_tenant_isolation ON public.school_houses
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY school_houses_tenant_isolation_permissive ON public.school_houses
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.school_activities ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.school_activities FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS school_activities_tenant_isolation ON public.school_activities;
    CREATE POLICY school_activities_tenant_isolation ON public.school_activities
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY school_activities_tenant_isolation_permissive ON public.school_activities
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.school_diary_entries ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.school_diary_entries FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS school_diary_entries_tenant_isolation ON public.school_diary_entries;
    CREATE POLICY school_diary_entries_tenant_isolation ON public.school_diary_entries
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY school_diary_entries_tenant_isolation_permissive ON public.school_diary_entries
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.ptm_bookings ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.ptm_bookings FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS ptm_bookings_tenant_isolation ON public.ptm_bookings;
    CREATE POLICY ptm_bookings_tenant_isolation ON public.ptm_bookings
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY ptm_bookings_tenant_isolation_permissive ON public.ptm_bookings
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.student_certificates ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.student_certificates FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS student_certificates_tenant_isolation ON public.student_certificates;
    CREATE POLICY student_certificates_tenant_isolation ON public.student_certificates
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY student_certificates_tenant_isolation_permissive ON public.student_certificates
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    ALTER TABLE public.student_promotion_records ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.student_promotion_records FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS student_promotion_records_tenant_isolation ON public.student_promotion_records;
    CREATE POLICY student_promotion_records_tenant_isolation ON public.student_promotion_records
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY student_promotion_records_tenant_isolation_permissive ON public.student_promotion_records
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_learning WHERE "migration_id" = '20261227225006_InitialLearning') THEN
    INSERT INTO public.__ef_migrations_learning (migration_id, product_version)
    VALUES ('20261227225006_InitialLearning', '10.0.16');
    END IF;
END $EF$;
COMMIT;


