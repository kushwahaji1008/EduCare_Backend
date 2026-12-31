-- V031: NotificationService Enhancements (Synced with EF Core Migration 20261231044517_NotificationServiceEnhancements)

BEGIN;

ALTER TABLE public.notification_templates
    ADD COLUMN IF NOT EXISTS created_at_utc timestamptz NOT NULL DEFAULT now(),
    ADD COLUMN IF NOT EXISTS created_by_user_id uuid NULL,
    ADD COLUMN IF NOT EXISTS event_key varchar(80) NOT NULL DEFAULT '',
    ADD COLUMN IF NOT EXISTS provider_template_id varchar(100) NULL,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS version integer NOT NULL DEFAULT 1;
CREATE INDEX IF NOT EXISTS ix_notification_templates_tenant_id_event_key_channel_locale
    ON public.notification_templates (tenant_id, event_key, channel, locale);

ALTER TABLE public.notification_deliveries
    ADD COLUMN IF NOT EXISTS announcement_id uuid NULL,
    ADD COLUMN IF NOT EXISTS attempt_count smallint NOT NULL DEFAULT 1,
    ADD COLUMN IF NOT EXISTS delivered_at_utc timestamptz NULL,
    ADD COLUMN IF NOT EXISTS destination_masked varchar(120) NOT NULL DEFAULT '',
    ADD COLUMN IF NOT EXISTS notification_id uuid NULL,
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL;
CREATE INDEX IF NOT EXISTS ix_notification_deliveries_tenant_id_provider_reference
    ON public.notification_deliveries (tenant_id, provider_reference);

ALTER TABLE public.in_app_notifications
    ADD COLUMN IF NOT EXISTS action_url varchar(300) NULL,
    ADD COLUMN IF NOT EXISTS created_by_user_id uuid NULL,
    ADD COLUMN IF NOT EXISTS priority varchar(20) NOT NULL DEFAULT 'Normal',
    ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz NULL;

CREATE TABLE IF NOT EXISTS public.announcements (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    branch_id uuid NULL,
    target_scope_type varchar(30) NOT NULL,
    target_scope_ids_json jsonb NULL,
    title varchar(160) NOT NULL,
    body varchar(8000) NOT NULL,
    channels_json jsonb NOT NULL,
    category varchar(40) NOT NULL,
    priority varchar(20) NOT NULL,
    attachment_file_id uuid NULL,
    status varchar(20) NOT NULL,
    estimated_recipients integer NOT NULL DEFAULT 0,
    estimated_credits integer NOT NULL DEFAULT 0,
    scheduled_at_utc timestamptz NULL,
    sent_at_utc timestamptz NULL,
    created_by_user_id uuid NOT NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now(),
    updated_at_utc timestamptz NULL
);
CREATE INDEX IF NOT EXISTS ix_announcements_tenant_id_status_scheduled_at_utc
    ON public.announcements (tenant_id, status, scheduled_at_utc);

CREATE TABLE IF NOT EXISTS public.notification_credit_transactions (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    tx_type varchar(24) NOT NULL,
    channel varchar(20) NULL,
    amount integer NOT NULL,
    balance_after integer NOT NULL,
    reference_id varchar(160) NOT NULL,
    reason varchar(300) NOT NULL,
    performed_by_user_id uuid NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_notification_credit_transactions_tenant_id_reference_id_tx_
    ON public.notification_credit_transactions (tenant_id, reference_id, tx_type);
CREATE INDEX IF NOT EXISTS ix_notification_credit_transactions_tenant_id_created_at_utc
    ON public.notification_credit_transactions (tenant_id, created_at_utc);

CREATE TABLE IF NOT EXISTS public.notification_dead_letters (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    job_id uuid NOT NULL,
    event_key varchar(80) NOT NULL,
    channel varchar(20) NOT NULL,
    recipient_user_id uuid NOT NULL,
    destination_masked varchar(120) NOT NULL,
    attempt_count integer NOT NULL,
    error_summary varchar(1000) NOT NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now(),
    resolved_at_utc timestamptz NULL,
    resolved_by_user_id uuid NULL
);
CREATE INDEX IF NOT EXISTS ix_notification_dead_letters_tenant_id_resolved_at_utc_created
    ON public.notification_dead_letters (tenant_id, resolved_at_utc, created_at_utc);

CREATE TABLE IF NOT EXISTS public.notification_dispatch_jobs (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    idempotency_key varchar(200) NOT NULL,
    event_key varchar(80) NOT NULL,
    category varchar(40) NOT NULL,
    announcement_id uuid NULL,
    notification_id uuid NULL,
    recipient_user_id uuid NOT NULL,
    channel varchar(20) NOT NULL,
    destination_address varchar(256) NOT NULL,
    destination_masked varchar(120) NOT NULL,
    subject varchar(200) NOT NULL,
    body varchar(8000) NOT NULL,
    locale varchar(16) NOT NULL,
    provider_template_id varchar(100) NULL,
    template_parameters_json jsonb NULL,
    status varchar(24) NOT NULL,
    attempt_count integer NOT NULL DEFAULT 0,
    next_attempt_at_utc timestamptz NOT NULL,
    last_error varchar(500) NULL,
    credit_reference_id varchar(160) NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now(),
    updated_at_utc timestamptz NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_notification_dispatch_jobs_tenant_id_idempotency_key
    ON public.notification_dispatch_jobs (tenant_id, idempotency_key);
CREATE INDEX IF NOT EXISTS ix_notification_dispatch_jobs_tenant_id_status_next_attempt_at
    ON public.notification_dispatch_jobs (tenant_id, status, next_attempt_at_utc);

CREATE TABLE IF NOT EXISTS public.notification_idempotency_records (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    idempotency_key varchar(200) NOT NULL,
    event_key varchar(80) NOT NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_notification_idempotency_records_tenant_id_idempotency_key
    ON public.notification_idempotency_records (tenant_id, idempotency_key);

CREATE TABLE IF NOT EXISTS public.notification_provider_webhook_logs (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    provider_name varchar(40) NOT NULL,
    provider_event_id varchar(160) NOT NULL,
    provider_message_id varchar(160) NULL,
    status_reported varchar(40) NOT NULL,
    signature_valid boolean NOT NULL,
    payload_sha256 varchar(64) NOT NULL,
    received_at_utc timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_notification_provider_webhook_logs_tenant_id_provider_name_
    ON public.notification_provider_webhook_logs (tenant_id, provider_name, provider_event_id);

CREATE TABLE IF NOT EXISTS public.notification_template_versions (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    template_id uuid NOT NULL,
    version integer NOT NULL,
    subject_template varchar(300) NULL,
    body_template varchar(4000) NOT NULL,
    provider_template_id varchar(100) NULL,
    changed_by_user_id uuid NOT NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX IF NOT EXISTS ix_notification_template_versions_tenant_id_template_id_version
    ON public.notification_template_versions (tenant_id, template_id, version);

CREATE TABLE IF NOT EXISTS public.tenant_message_usage (
    tenant_id uuid PRIMARY KEY,
    credit_balance integer NOT NULL DEFAULT 0,
    sms_used integer NOT NULL DEFAULT 0,
    whats_app_used integer NOT NULL DEFAULT 0,
    email_sent integer NOT NULL DEFAULT 0,
    updated_at_utc timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_tenant_message_usage_non_negative CHECK (credit_balance >= 0)
);

CREATE TABLE IF NOT EXISTS public.user_notification_preferences (
    tenant_id uuid NOT NULL,
    user_id uuid NOT NULL,
    category varchar(40) NOT NULL,
    in_app_enabled boolean NOT NULL DEFAULT true,
    email_enabled boolean NOT NULL DEFAULT true,
    sms_enabled boolean NOT NULL DEFAULT true,
    whats_app_enabled boolean NOT NULL DEFAULT true,
    updated_at_utc timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (tenant_id, user_id, category)
);

-- FORCE ROW LEVEL SECURITY + append-only credit & webhook audit logs
DO $$
DECLARE
    tbl text;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'announcements',
        'notification_credit_transactions',
        'notification_dead_letters',
        'notification_dispatch_jobs',
        'notification_idempotency_records',
        'notification_provider_webhook_logs',
        'notification_template_versions',
        'tenant_message_usage',
        'user_notification_preferences'
    ]
    LOOP
        EXECUTE format('ALTER TABLE public.%I ENABLE ROW LEVEL SECURITY', tbl);
        EXECUTE format('ALTER TABLE public.%I FORCE ROW LEVEL SECURITY', tbl);
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I', tbl || '_tenant_isolation', tbl);
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I', tbl || '_tenant_isolation_permissive', tbl);
        EXECUTE format(
            'CREATE POLICY %I ON public.%I AS RESTRICTIVE FOR ALL USING (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid)',
            tbl || '_tenant_isolation', tbl);
        EXECUTE format(
            'CREATE POLICY %I ON public.%I AS PERMISSIVE FOR ALL USING (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid)',
            tbl || '_tenant_isolation_permissive', tbl);
        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
            IF tbl IN ('notification_credit_transactions', 'notification_provider_webhook_logs') THEN
                EXECUTE format('REVOKE UPDATE, DELETE, TRUNCATE ON public.%I FROM educare_app', tbl);
                EXECUTE format('GRANT SELECT, INSERT ON public.%I TO educare_app', tbl);
            ELSE
                EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON public.%I TO educare_app', tbl);
            END IF;
        END IF;
    END LOOP;
END $$;

COMMIT;
