-- V023: AcademicService Enhancements (Synced with EF Core Migration 20261230200441_AcademicServiceEnhancements)
-- Adds School/Coaching/Hybrid lifecycle metadata, partial unique index for single active session,
-- batch enrollment bounds, composite FKs, teacher allocation uniqueness, substitute_assignments,
-- syllabus_units, and FORCE ROW LEVEL SECURITY for tenant isolation.

BEGIN;

-- 1. Academic Sessions
ALTER TABLE public.academic_sessions
    ADD COLUMN IF NOT EXISTS status varchar(24) NOT NULL DEFAULT 'Planned',
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

UPDATE public.academic_sessions SET status = CASE WHEN is_current THEN 'Active' ELSE 'Planned' END WHERE status = '' OR status IS NULL;

ALTER TABLE public.academic_sessions
    DROP CONSTRAINT IF EXISTS ck_academic_sessions_dates,
    ADD CONSTRAINT ck_academic_sessions_dates CHECK (end_date > start_date);

CREATE UNIQUE INDEX IF NOT EXISTS ix_academic_sessions_one_active_per_tenant
    ON public.academic_sessions (tenant_id) WHERE is_current = true;

-- 2. Rooms & Timetable Periods
ALTER TABLE public.rooms
    ADD COLUMN IF NOT EXISTS room_type varchar(40) NOT NULL DEFAULT 'Classroom',
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

ALTER TABLE public.rooms
    DROP CONSTRAINT IF EXISTS ck_rooms_capacity_positive,
    ADD CONSTRAINT ck_rooms_capacity_positive CHECK (capacity > 0);

ALTER TABLE public.timetable_periods
    ADD COLUMN IF NOT EXISTS is_break boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS is_active boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

DO $$ BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ak_timetable_periods_tenant_id') THEN
        ALTER TABLE public.timetable_periods ADD CONSTRAINT ak_timetable_periods_tenant_id UNIQUE (tenant_id, id);
    END IF;
END $$;

DROP INDEX IF EXISTS public.ix_timetable_periods_tenant_id_branch_id_sort_order;
CREATE UNIQUE INDEX ix_timetable_periods_tenant_id_branch_id_sort_order
    ON public.timetable_periods (tenant_id, branch_id, sort_order);

ALTER TABLE public.timetable_periods
    DROP CONSTRAINT IF EXISTS ck_timetable_periods_time_range,
    ADD CONSTRAINT ck_timetable_periods_time_range CHECK (end_time > start_time);

-- 3. Classes & Sections
ALTER TABLE public.classes
    ADD COLUMN IF NOT EXISTS is_active boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

CREATE INDEX IF NOT EXISTS ix_classes_tenant_id_branch_id_is_active
    ON public.classes (tenant_id, branch_id, is_active);

ALTER TABLE public.sections
    ADD COLUMN IF NOT EXISTS room_id uuid NULL,
    ADD COLUMN IF NOT EXISTS class_teacher_employee_id uuid NULL,
    ADD COLUMN IF NOT EXISTS is_active boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

ALTER TABLE public.sections
    DROP CONSTRAINT IF EXISTS ck_sections_capacity_positive,
    ADD CONSTRAINT ck_sections_capacity_positive CHECK (capacity > 0);

CREATE INDEX IF NOT EXISTS ix_sections_tenant_id_room_id ON public.sections (tenant_id, room_id);
DO $$ BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_sections_rooms_tenant_id_room_id') THEN
        ALTER TABLE public.sections ADD CONSTRAINT fk_sections_rooms_tenant_id_room_id
            FOREIGN KEY (tenant_id, room_id) REFERENCES public.rooms (tenant_id, id) ON DELETE RESTRICT;
    END IF;
END $$;

-- 4. Courses & Batches
ALTER TABLE public.courses
    ADD COLUMN IF NOT EXISTS duration_weeks integer NULL,
    ADD COLUMN IF NOT EXISTS is_active boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

CREATE INDEX IF NOT EXISTS ix_courses_tenant_id_branch_id_is_active
    ON public.courses (tenant_id, branch_id, is_active);

ALTER TABLE public.batches
    ADD COLUMN IF NOT EXISTS enrolled_count integer NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS room_id uuid NULL,
    ADD COLUMN IF NOT EXISTS status varchar(24) NOT NULL DEFAULT 'Active',
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

UPDATE public.batches SET status = 'Active' WHERE status = '' OR status IS NULL;

ALTER TABLE public.batches
    DROP CONSTRAINT IF EXISTS ck_batches_capacity_bounds,
    ADD CONSTRAINT ck_batches_capacity_bounds CHECK (capacity > 0 AND enrolled_count >= 0 AND enrolled_count <= capacity),
    DROP CONSTRAINT IF EXISTS ck_batches_dates,
    ADD CONSTRAINT ck_batches_dates CHECK (end_date IS NULL OR end_date > start_date);

CREATE INDEX IF NOT EXISTS ix_batches_tenant_id_room_id ON public.batches (tenant_id, room_id);
CREATE INDEX IF NOT EXISTS ix_batches_tenant_id_status_is_active ON public.batches (tenant_id, status, is_active);
DO $$ BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_batches_rooms_tenant_id_room_id') THEN
        ALTER TABLE public.batches ADD CONSTRAINT fk_batches_rooms_tenant_id_room_id
            FOREIGN KEY (tenant_id, room_id) REFERENCES public.rooms (tenant_id, id) ON DELETE RESTRICT;
    END IF;
END $$;

-- 5. Subjects
ALTER TABLE public.subjects
    ADD COLUMN IF NOT EXISTS subject_type varchar(24) NOT NULL DEFAULT 'Core',
    ADD COLUMN IF NOT EXISTS description varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

UPDATE public.subjects SET subject_type = 'Core' WHERE subject_type = '' OR subject_type IS NULL;

CREATE INDEX IF NOT EXISTS ix_subjects_tenant_id_subject_type_is_active
    ON public.subjects (tenant_id, subject_type, is_active);

-- 6. Teacher Assignments
ALTER TABLE public.teacher_assignments
    ADD COLUMN IF NOT EXISTS branch_id uuid NULL,
    ADD COLUMN IF NOT EXISTS academic_session_id uuid NULL,
    ADD COLUMN IF NOT EXISTS weekly_periods integer NOT NULL DEFAULT 1,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

ALTER TABLE public.teacher_assignments
    DROP CONSTRAINT IF EXISTS ck_teacher_assignments_weekly_periods,
    ADD CONSTRAINT ck_teacher_assignments_weekly_periods CHECK (weekly_periods >= 0 AND weekly_periods <= 60),
    DROP CONSTRAINT IF EXISTS ck_teacher_assignments_scope_xor,
    ADD CONSTRAINT ck_teacher_assignments_scope_xor CHECK ((section_id IS NULL) <> (batch_id IS NULL));

CREATE INDEX IF NOT EXISTS ix_teacher_assignments_tenant_id_academic_session_id
    ON public.teacher_assignments (tenant_id, academic_session_id);
CREATE INDEX IF NOT EXISTS ix_teacher_assignments_tenant_id_branch_id_academic_session_id
    ON public.teacher_assignments (tenant_id, branch_id, academic_session_id);

CREATE UNIQUE INDEX IF NOT EXISTS ix_teacher_assignments_unique_scope
    ON public.teacher_assignments (
        tenant_id,
        COALESCE(academic_session_id, '00000000-0000-0000-0000-000000000000'::uuid),
        teacher_employee_id,
        subject_id,
        COALESCE(section_id, '00000000-0000-0000-0000-000000000000'::uuid),
        COALESCE(batch_id, '00000000-0000-0000-0000-000000000000'::uuid));

-- 7. Timetable Entries
ALTER TABLE public.timetable_entries
    ADD COLUMN IF NOT EXISTS period_id uuid NULL,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

DO $$ BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ak_timetable_entries_tenant_id') THEN
        ALTER TABLE public.timetable_entries ADD CONSTRAINT ak_timetable_entries_tenant_id UNIQUE (tenant_id, id);
    END IF;
END $$;

ALTER TABLE public.timetable_entries
    DROP CONSTRAINT IF EXISTS ck_timetable_entries_time_range,
    ADD CONSTRAINT ck_timetable_entries_time_range CHECK (end_time > start_time),
    DROP CONSTRAINT IF EXISTS ck_timetable_entries_scope_xor,
    ADD CONSTRAINT ck_timetable_entries_scope_xor CHECK ((section_id IS NULL) OR (batch_id IS NULL));

CREATE INDEX IF NOT EXISTS ix_timetable_entries_tenant_id_branch_id_section_id_status
    ON public.timetable_entries (tenant_id, branch_id, section_id, status);
CREATE INDEX IF NOT EXISTS ix_timetable_entries_tenant_id_branch_id_batch_id_status
    ON public.timetable_entries (tenant_id, branch_id, batch_id, status);
CREATE INDEX IF NOT EXISTS ix_timetable_entries_tenant_id_period_id
    ON public.timetable_entries (tenant_id, period_id);

-- 8. Substitute Assignments (RLS enforced)
CREATE TABLE IF NOT EXISTS public.substitute_assignments (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    branch_id uuid NOT NULL,
    academic_session_id uuid NOT NULL,
    timetable_entry_id uuid NOT NULL,
    substitution_date date NOT NULL,
    period_id uuid NULL,
    start_time time without time zone NOT NULL,
    end_time time without time zone NOT NULL,
    absent_teacher_employee_id uuid NOT NULL,
    substitute_teacher_employee_id uuid NOT NULL,
    section_id uuid NULL,
    batch_id uuid NULL,
    subject_id uuid NOT NULL,
    room_id uuid NULL,
    reason varchar(500) NULL,
    status varchar(24) NOT NULL,
    assigned_by_user_id uuid NOT NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now(),
    updated_at_utc timestamptz NULL,
    created_by varchar(120) NOT NULL DEFAULT 'system',
    CONSTRAINT ck_substitute_assignments_time_range CHECK (end_time > start_time),
    CONSTRAINT fk_substitute_assignments_academic_sessions_tenant_id_academic FOREIGN KEY (tenant_id, academic_session_id) REFERENCES public.academic_sessions (tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_substitute_assignments_subjects_tenant_id_subject_id FOREIGN KEY (tenant_id, subject_id) REFERENCES public.subjects (tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_substitute_assignments_timetable_entries_tenant_id_timetabl FOREIGN KEY (tenant_id, timetable_entry_id) REFERENCES public.timetable_entries (tenant_id, id) ON DELETE RESTRICT
);

CREATE INDEX IF NOT EXISTS ix_substitute_assignments_tenant_id_substitution_date_substitu
    ON public.substitute_assignments (tenant_id, substitution_date, substitute_teacher_employee_id);
CREATE INDEX IF NOT EXISTS ix_substitute_assignments_tenant_id_timetable_entry_id_substit
    ON public.substitute_assignments (tenant_id, timetable_entry_id, substitution_date);

-- 9. Syllabus Units (RLS enforced)
CREATE TABLE IF NOT EXISTS public.syllabus_units (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    branch_id uuid NOT NULL,
    academic_session_id uuid NOT NULL,
    subject_id uuid NOT NULL,
    scope_type varchar(24) NOT NULL,
    scope_id uuid NOT NULL,
    unit_number integer NOT NULL,
    unit_title varchar(200) NOT NULL,
    description varchar(1000) NULL,
    completion_percentage integer NOT NULL DEFAULT 0,
    completed_at_utc timestamptz NULL,
    updated_by_user_id uuid NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now(),
    updated_at_utc timestamptz NULL,
    created_by varchar(120) NOT NULL DEFAULT 'system',
    CONSTRAINT ck_syllabus_units_completion_bounds CHECK (completion_percentage >= 0 AND completion_percentage <= 100),
    CONSTRAINT ck_syllabus_units_unit_number_positive CHECK (unit_number > 0),
    CONSTRAINT fk_syllabus_units_academic_sessions_tenant_id_academic_session FOREIGN KEY (tenant_id, academic_session_id) REFERENCES public.academic_sessions (tenant_id, id) ON DELETE RESTRICT,
    CONSTRAINT fk_syllabus_units_subjects_tenant_id_subject_id FOREIGN KEY (tenant_id, subject_id) REFERENCES public.subjects (tenant_id, id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX IF NOT EXISTS ix_syllabus_units_tenant_id_subject_id_scope_type_scope_id_uni
    ON public.syllabus_units (tenant_id, subject_id, scope_type, scope_id, unit_number);
CREATE INDEX IF NOT EXISTS ix_syllabus_units_tenant_id_scope_type_scope_id
    ON public.syllabus_units (tenant_id, scope_type, scope_id);

-- 10. Row-Level Security (FORCE) + App Role Grants
ALTER TABLE public.substitute_assignments ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.substitute_assignments FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS substitute_assignments_tenant_isolation ON public.substitute_assignments;
DROP POLICY IF EXISTS substitute_assignments_tenant_isolation_permissive ON public.substitute_assignments;
CREATE POLICY substitute_assignments_tenant_isolation ON public.substitute_assignments AS RESTRICTIVE FOR ALL
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
CREATE POLICY substitute_assignments_tenant_isolation_permissive ON public.substitute_assignments AS PERMISSIVE FOR ALL
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

ALTER TABLE public.syllabus_units ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.syllabus_units FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS syllabus_units_tenant_isolation ON public.syllabus_units;
DROP POLICY IF EXISTS syllabus_units_tenant_isolation_permissive ON public.syllabus_units;
CREATE POLICY syllabus_units_tenant_isolation ON public.syllabus_units AS RESTRICTIVE FOR ALL
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
CREATE POLICY syllabus_units_tenant_isolation_permissive ON public.syllabus_units AS PERMISSIVE FOR ALL
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

DO $$ BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
        GRANT SELECT, INSERT, UPDATE, DELETE ON public.substitute_assignments, public.syllabus_units TO educare_app;
    END IF;
END $$;

COMMIT;
