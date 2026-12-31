-- V032: AnalyticsService Enhancements (Synced with EF Core Migration 20261231045732_AnalyticsServiceEnhancements)

BEGIN;

ALTER TABLE public.report_export_jobs
    ADD COLUMN IF NOT EXISTS error_message varchar(1000) NULL,
    ADD COLUMN IF NOT EXISTS format varchar(10) NOT NULL DEFAULT 'csv',
    ADD COLUMN IF NOT EXISTS output_file_id uuid NULL;

ALTER TABLE public.ai_content_drafts
    ADD COLUMN IF NOT EXISTS requires_human_review boolean NOT NULL DEFAULT true;

CREATE TABLE IF NOT EXISTS public.ai_usage_logs (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    user_id uuid NOT NULL,
    feature_type varchar(40) NOT NULL,
    prompt_summary varchar(500) NOT NULL,
    input_tokens integer NOT NULL,
    output_tokens integer NOT NULL,
    total_tokens integer NOT NULL,
    status varchar(24) NOT NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS ix_ai_usage_logs_tenant_id_created_at_utc
    ON public.ai_usage_logs (tenant_id, created_at_utc);

CREATE TABLE IF NOT EXISTS public.automation_execution_logs (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    rule_id uuid NOT NULL,
    rule_version integer NOT NULL,
    trigger_payload_json jsonb NOT NULL,
    status varchar(20) NOT NULL,
    attempt_count smallint NOT NULL DEFAULT 1,
    error_message varchar(1000) NULL,
    executed_at_utc timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS ix_automation_execution_logs_tenant_id_rule_id_executed_at_utc
    ON public.automation_execution_logs (tenant_id, rule_id, executed_at_utc);

CREATE TABLE IF NOT EXISTS public.automation_rules (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    name varchar(140) NOT NULL,
    version integer NOT NULL DEFAULT 1,
    trigger_type varchar(20) NOT NULL,
    trigger_key varchar(80) NOT NULL,
    conditions_json jsonb NOT NULL,
    actions_json jsonb NOT NULL,
    is_active boolean NOT NULL DEFAULT true,
    created_by_user_id uuid NOT NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now(),
    updated_at_utc timestamptz NULL
);
CREATE INDEX IF NOT EXISTS ix_automation_rules_tenant_id_trigger_key_is_active
    ON public.automation_rules (tenant_id, trigger_key, is_active);

CREATE TABLE IF NOT EXISTS public.saved_reports (
    id uuid PRIMARY KEY,
    tenant_id uuid NOT NULL,
    branch_id uuid NULL,
    name varchar(140) NOT NULL,
    report_type varchar(60) NOT NULL,
    filters_json jsonb NOT NULL,
    columns_json jsonb NOT NULL,
    schedule_cron varchar(60) NULL,
    is_shared boolean NOT NULL DEFAULT false,
    owner_user_id uuid NOT NULL,
    last_run_at_utc timestamptz NULL,
    created_at_utc timestamptz NOT NULL DEFAULT now(),
    updated_at_utc timestamptz NULL
);
CREATE INDEX IF NOT EXISTS ix_saved_reports_tenant_id_owner_user_id
    ON public.saved_reports (tenant_id, owner_user_id);

CREATE TABLE IF NOT EXISTS public.tenant_ai_quotas (
    tenant_id uuid PRIMARY KEY,
    monthly_limit_tokens integer NOT NULL,
    tokens_used_current_month integer NOT NULL DEFAULT 0,
    period_key varchar(10) NOT NULL,
    updated_at_utc timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_tenant_ai_quotas_non_negative CHECK (tokens_used_current_month >= 0)
);

-- FORCE ROW LEVEL SECURITY + append-only AI & automation logs
DO $$
DECLARE
    tbl text;
BEGIN
    FOREACH tbl IN ARRAY ARRAY['ai_usage_logs', 'automation_execution_logs', 'automation_rules', 'saved_reports', 'tenant_ai_quotas']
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
            IF tbl IN ('ai_usage_logs', 'automation_execution_logs') THEN
                EXECUTE format('REVOKE UPDATE, DELETE, TRUNCATE ON public.%I FROM educare_app', tbl);
                EXECUTE format('GRANT SELECT, INSERT ON public.%I TO educare_app', tbl);
            ELSE
                EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON public.%I TO educare_app', tbl);
            END IF;
        END IF;
    END LOOP;
END $$;

COMMIT;
