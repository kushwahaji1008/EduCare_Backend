-- V026: LearningService Enhancements (Synced with EF Core Migration 20261231030559_LearningServiceEnhancements)

BEGIN;

ALTER TABLE public.lms_courses
    ADD COLUMN IF NOT EXISTS branch_id uuid NULL,
    ADD COLUMN IF NOT EXISTS academic_session_id uuid NULL,
    ADD COLUMN IF NOT EXISTS subject_id uuid NULL,
    ADD COLUMN IF NOT EXISTS scope_type varchar(24) NULL,
    ADD COLUMN IF NOT EXISTS scope_id uuid NULL,
    ADD COLUMN IF NOT EXISTS cover_image_object_key varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS status varchar(24) NOT NULL DEFAULT 'Draft',
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

UPDATE public.lms_courses
SET status = 'Published'
WHERE is_published = true AND status = 'Draft';

CREATE INDEX IF NOT EXISTS ix_lms_courses_tenant_id_status_is_published
    ON public.lms_courses (tenant_id, status, is_published);

ALTER TABLE public.lms_modules
    ADD COLUMN IF NOT EXISTS is_published boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

ALTER TABLE public.lms_lessons
    ADD COLUMN IF NOT EXISTS is_published boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

ALTER TABLE public.assignments
    ADD COLUMN IF NOT EXISTS subject_id uuid NULL,
    ADD COLUMN IF NOT EXISTS scope_type varchar(24) NULL,
    ADD COLUMN IF NOT EXISTS scope_id uuid NULL,
    ADD COLUMN IF NOT EXISTS attachment_object_key varchar(500) NULL,
    ADD COLUMN IF NOT EXISTS allow_late_submission boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS status varchar(24) NOT NULL DEFAULT 'Published',
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

CREATE INDEX IF NOT EXISTS ix_assignments_tenant_id_status
    ON public.assignments (tenant_id, status);

ALTER TABLE public.assignment_submissions
    ADD COLUMN IF NOT EXISTS is_late boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS version_number integer NOT NULL DEFAULT 1,
    ADD COLUMN IF NOT EXISTS previous_submission_json jsonb NULL,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL;

ALTER TABLE public.doubt_tickets
    ADD COLUMN IF NOT EXISTS subject_id uuid NULL,
    ADD COLUMN IF NOT EXISTS lms_lesson_id uuid NULL,
    ADD COLUMN IF NOT EXISTS title varchar(200) NOT NULL DEFAULT '',
    ADD COLUMN IF NOT EXISTS resolved_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS created_by varchar(120) NOT NULL DEFAULT 'system';

UPDATE public.doubt_tickets
SET title = left(question_text, 120)
WHERE title = '';

DO $$ BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'ak_doubt_tickets_tenant_id'
    ) THEN
        ALTER TABLE public.doubt_tickets
            ADD CONSTRAINT ak_doubt_tickets_tenant_id UNIQUE (tenant_id, id);
    END IF;
END $$;

CREATE TABLE IF NOT EXISTS public.doubt_messages (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    doubt_ticket_id uuid NOT NULL,
    sender_user_id uuid NOT NULL,
    sender_role varchar(40) NOT NULL,
    message_text varchar(4000) NOT NULL,
    attachment_object_key varchar(500) NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now(),
    created_by varchar(120) NOT NULL DEFAULT 'system',
    CONSTRAINT fk_doubt_messages_doubt_tickets_tenant_id_doubt_ticket_id
        FOREIGN KEY (tenant_id, doubt_ticket_id)
        REFERENCES public.doubt_tickets (tenant_id, id)
        ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_doubt_messages_tenant_id_doubt_ticket_id_created_at_utc
    ON public.doubt_messages (tenant_id, doubt_ticket_id, created_at_utc);

-- FORCE ROW LEVEL SECURITY + app role grants
ALTER TABLE public.doubt_messages ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.doubt_messages FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS doubt_messages_tenant_isolation ON public.doubt_messages;
DROP POLICY IF EXISTS doubt_messages_tenant_isolation_permissive ON public.doubt_messages;
CREATE POLICY doubt_messages_tenant_isolation ON public.doubt_messages AS RESTRICTIVE FOR ALL
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
CREATE POLICY doubt_messages_tenant_isolation_permissive ON public.doubt_messages AS PERMISSIVE FOR ALL
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

DO $$ BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
        GRANT SELECT, INSERT, UPDATE, DELETE ON public.doubt_messages TO educare_app;
    END IF;
END $$;

COMMIT;
