-- V018: Admissions CRM Enterprise Upgrade (Lead scoring, normalized phones, follow-up lifecycle,
-- assignment history, demo conflict indexes, status history, communications, idempotent enrollment
-- records, and CRM workflow settings). Keeps 100% backwards compatibility with existing rows.
START TRANSACTION;

-- 1. Extend existing leads table
ALTER TABLE public.leads
    ADD COLUMN IF NOT EXISTS normalized_phone character varying(24) NOT NULL DEFAULT '',
    ADD COLUMN IF NOT EXISTS campaign_name character varying(120),
    ADD COLUMN IF NOT EXISTS campaign_reference character varying(120),
    ADD COLUMN IF NOT EXISTS preferred_contact_method character varying(24),
    ADD COLUMN IF NOT EXISTS lead_score integer NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS lead_score_band character varying(16) NOT NULL DEFAULT 'Cold',
    ADD COLUMN IF NOT EXISTS score_breakdown_json text NOT NULL DEFAULT '[]',
    ADD COLUMN IF NOT EXISTS last_contacted_at_utc timestamptz,
    ADD COLUMN IF NOT EXISTS created_by_user_id uuid,
    ADD COLUMN IF NOT EXISTS updated_by_user_id uuid;

UPDATE public.leads
SET normalized_phone = regexp_replace(phone, '\D', '', 'g')
WHERE normalized_phone = '';

CREATE INDEX IF NOT EXISTS ix_leads_tenant_id_normalized_phone
    ON public.leads (tenant_id, normalized_phone);
CREATE INDEX IF NOT EXISTS ix_leads_tenant_id_branch_id_assigned_counsellor_user_id
    ON public.leads (tenant_id, branch_id, assigned_counsellor_user_id);

-- 2. Extend existing follow_ups table
ALTER TABLE public.follow_ups
    ADD COLUMN IF NOT EXISTS branch_id uuid,
    ADD COLUMN IF NOT EXISTS status character varying(24) NOT NULL DEFAULT 'Completed',
    ADD COLUMN IF NOT EXISTS completed_at_utc timestamptz,
    ADD COLUMN IF NOT EXISTS rescheduled_from_id uuid;

CREATE INDEX IF NOT EXISTS ix_follow_ups_tenant_id_status_scheduled_next_at_utc
    ON public.follow_ups (tenant_id, status, scheduled_next_at_utc);

-- 3. Extend existing demo_sessions table
ALTER TABLE public.demo_sessions
    ADD COLUMN IF NOT EXISTS batch_id uuid,
    ADD COLUMN IF NOT EXISTS teacher_employee_id uuid,
    ADD COLUMN IF NOT EXISTS room_id character varying(80),
    ADD COLUMN IF NOT EXISTS ends_at_utc timestamptz,
    ADD COLUMN IF NOT EXISTS created_by_user_id uuid,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NOT NULL DEFAULT now();

CREATE INDEX IF NOT EXISTS ix_demo_sessions_tenant_id_teacher_employee_id_scheduled_at_utc
    ON public.demo_sessions (tenant_id, teacher_employee_id, scheduled_at_utc);
CREATE INDEX IF NOT EXISTS ix_demo_sessions_tenant_id_room_id_scheduled_at_utc
    ON public.demo_sessions (tenant_id, room_id, scheduled_at_utc);

-- 4. Extend admission_checklist_templates
ALTER TABLE public.admission_checklist_templates
    ADD COLUMN IF NOT EXISTS program_code character varying(80);

-- 5. Extend admissions table
ALTER TABLE public.admissions
    ADD COLUMN IF NOT EXISTS target_session_id uuid,
    ADD COLUMN IF NOT EXISTS target_class_or_batch_id uuid,
    ADD COLUMN IF NOT EXISTS assigned_reviewer_user_id uuid,
    ADD COLUMN IF NOT EXISTS reviewed_by_user_id uuid,
    ADD COLUMN IF NOT EXISTS reviewed_at_utc timestamptz,
    ADD COLUMN IF NOT EXISTS submitted_at_utc timestamptz,
    ADD COLUMN IF NOT EXISTS created_by_user_id uuid,
    ADD COLUMN IF NOT EXISTS updated_by_user_id uuid;

CREATE INDEX IF NOT EXISTS ix_admissions_tenant_id_branch_id_status
    ON public.admissions (tenant_id, branch_id, status);
CREATE INDEX IF NOT EXISTS ix_admissions_tenant_id_lead_id
    ON public.admissions (tenant_id, lead_id);

-- 6. Extend admission_documents table
ALTER TABLE public.admission_documents
    ADD COLUMN IF NOT EXISTS rejection_reason character varying(500),
    ADD COLUMN IF NOT EXISTS reupload_requested boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS replaced_by_document_id uuid,
    ADD COLUMN IF NOT EXISTS verified_by_user_id uuid,
    ADD COLUMN IF NOT EXISTS verified_at_utc timestamptz;

-- 7. Extend admission_reviews table
ALTER TABLE public.admission_reviews
    ADD COLUMN IF NOT EXISTS action character varying(40) NOT NULL DEFAULT 'Decision',
    ADD COLUMN IF NOT EXISTS reason character varying(500);

-- 8. New tables
CREATE TABLE IF NOT EXISTS public.lead_assignment_history (
    id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    lead_id uuid NOT NULL,
    previous_counsellor_user_id uuid,
    new_counsellor_user_id uuid,
    assigned_by_user_id uuid NOT NULL,
    strategy character varying(32) NOT NULL,
    reason character varying(300),
    assigned_at_utc timestamptz NOT NULL,
    CONSTRAINT pk_lead_assignment_history PRIMARY KEY (id),
    CONSTRAINT fk_lead_assignment_history_leads_tenant_id_lead_id
        FOREIGN KEY (tenant_id, lead_id) REFERENCES public.leads (tenant_id, id) ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS ix_lead_assignment_history_tenant_id_lead_id_assigned_at_utc
    ON public.lead_assignment_history (tenant_id, lead_id, assigned_at_utc);

CREATE TABLE IF NOT EXISTS public.admission_status_history (
    id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    entity_type character varying(32) NOT NULL,
    entity_id uuid NOT NULL,
    previous_status character varying(40) NOT NULL,
    new_status character varying(40) NOT NULL,
    changed_by_user_id uuid,
    reason character varying(500),
    changed_at_utc timestamptz NOT NULL,
    CONSTRAINT pk_admission_status_history PRIMARY KEY (id)
);
CREATE INDEX IF NOT EXISTS ix_admission_status_history_tenant_id_entity
    ON public.admission_status_history (tenant_id, entity_type, entity_id, changed_at_utc);

CREATE TABLE IF NOT EXISTS public.admission_communications (
    id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    lead_id uuid,
    application_id uuid,
    channel character varying(32) NOT NULL,
    direction character varying(16) NOT NULL,
    subject character varying(200),
    message character varying(4000) NOT NULL,
    delivery_status character varying(24) NOT NULL,
    external_reference character varying(160),
    created_by_user_id uuid,
    sent_at_utc timestamptz NOT NULL,
    CONSTRAINT pk_admission_communications PRIMARY KEY (id)
);
CREATE INDEX IF NOT EXISTS ix_admission_communications_tenant_id_lead_id_sent_at_utc
    ON public.admission_communications (tenant_id, lead_id, sent_at_utc);
CREATE INDEX IF NOT EXISTS ix_admission_communications_tenant_id_application_id_sent_at_utc
    ON public.admission_communications (tenant_id, application_id, sent_at_utc);

CREATE TABLE IF NOT EXISTS public.admission_enrollment_records (
    id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    application_id uuid NOT NULL,
    student_id uuid,
    guardian_id uuid,
    enrollment_id uuid,
    admission_number character varying(64),
    enrollment_reference character varying(64) NOT NULL,
    idempotency_key character varying(128),
    status character varying(24) NOT NULL,
    error_message character varying(1000),
    attempt_count integer NOT NULL DEFAULT 1,
    created_by_user_id uuid NOT NULL,
    created_at_utc timestamptz NOT NULL,
    updated_at_utc timestamptz NOT NULL,
    CONSTRAINT pk_admission_enrollment_records PRIMARY KEY (id),
    CONSTRAINT fk_admission_enrollment_records_admissions_tenant_id_application_id
        FOREIGN KEY (tenant_id, application_id) REFERENCES public.admissions (tenant_id, id) ON DELETE CASCADE
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_admission_enrollment_records_tenant_id_application_id
    ON public.admission_enrollment_records (tenant_id, application_id);

CREATE TABLE IF NOT EXISTS public.admission_crm_settings (
    tenant_id uuid NOT NULL,
    require_verified_docs_before_approval boolean NOT NULL DEFAULT true,
    allow_duplicate_active_applications boolean NOT NULL DEFAULT false,
    default_assignment_strategy character varying(32) NOT NULL DEFAULT 'Manual',
    hot_score_threshold integer NOT NULL DEFAULT 70,
    warm_score_threshold integer NOT NULL DEFAULT 40,
    lost_reasons_json text NOT NULL DEFAULT '[]',
    follow_up_outcomes_json text NOT NULL DEFAULT '[]',
    scoring_weights_json text NOT NULL DEFAULT '{}',
    updated_by_user_id uuid,
    updated_at_utc timestamptz NOT NULL,
    CONSTRAINT pk_admission_crm_settings PRIMARY KEY (tenant_id)
);

-- 9. Enforce fail-closed ENABLE + FORCE ROW LEVEL SECURITY on all new tables
DO $$
DECLARE
    v_tbl text;
BEGIN
    FOREACH v_tbl IN ARRAY ARRAY[
        'lead_assignment_history',
        'admission_status_history',
        'admission_communications',
        'admission_enrollment_records',
        'admission_crm_settings'
    ]
    LOOP
        EXECUTE format('ALTER TABLE public.%I ENABLE ROW LEVEL SECURITY;', v_tbl);
        EXECUTE format('ALTER TABLE public.%I FORCE ROW LEVEL SECURITY;', v_tbl);
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I;', v_tbl || '_tenant_isolation', v_tbl);
        EXECUTE format(
            'CREATE POLICY %I ON public.%I USING (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid);',
            v_tbl || '_tenant_isolation', v_tbl);
        EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON public.%I TO educare_app;', v_tbl);
    END LOOP;
END
$$;

INSERT INTO public.__ef_migrations_crm (migration_id, product_version)
VALUES ('20261230184350_UpgradeAdmissionsCrm', '10.0.16')
ON CONFLICT DO NOTHING;

COMMIT;
