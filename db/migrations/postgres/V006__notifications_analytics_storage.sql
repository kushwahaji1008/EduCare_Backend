-- V006: CommunicationsDbContext + AutomationDbContext (StorageService is stateless S3/ClamAV/HMAC)


-- === Source: communications_up.sql ===
CREATE TABLE IF NOT EXISTS public.__ef_migrations_communications (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_communications PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    CREATE TABLE in_app_notifications (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        recipient_user_id uuid NOT NULL,
        notice_id uuid,
        category character varying(40) NOT NULL,
        title character varying(200) NOT NULL,
        body character varying(2000) NOT NULL,
        is_read boolean NOT NULL,
        read_at_utc timestamptz,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_in_app_notifications PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    CREATE TABLE notices (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid,
        audience_scope character varying(24) NOT NULL,
        category character varying(40) NOT NULL,
        title character varying(200) NOT NULL,
        body character varying(4000) NOT NULL,
        published_by_user_id uuid NOT NULL,
        published_at_utc timestamptz NOT NULL,
        expires_at_utc timestamptz,
        CONSTRAINT pk_notices PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    CREATE TABLE notification_deliveries (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        recipient_user_id uuid,
        channel character varying(20) NOT NULL,
        category character varying(40) NOT NULL,
        recipient_address character varying(256) NOT NULL,
        template_code character varying(64),
        locale character varying(16) NOT NULL,
        status character varying(24) NOT NULL,
        provider_name character varying(40),
        provider_reference character varying(160),
        retry_count integer NOT NULL,
        last_error character varying(500),
        created_at_utc timestamptz NOT NULL,
        sent_at_utc timestamptz,
        CONSTRAINT pk_notification_deliveries PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    CREATE TABLE notification_preferences (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        user_id uuid NOT NULL,
        channel character varying(20) NOT NULL,
        category character varying(40) NOT NULL,
        is_opted_out boolean NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_notification_preferences PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    CREATE TABLE notification_templates (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(64) NOT NULL,
        channel character varying(20) NOT NULL,
        locale character varying(16) NOT NULL,
        subject_template character varying(300),
        body_template character varying(4000) NOT NULL,
        is_active boolean NOT NULL,
        CONSTRAINT pk_notification_templates PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    CREATE TABLE push_device_tokens (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        user_id uuid NOT NULL,
        platform character varying(16) NOT NULL,
        device_token character varying(512) NOT NULL,
        is_active boolean NOT NULL,
        registered_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_push_device_tokens PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    CREATE TABLE safeguarded_messages (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        sender_user_id uuid NOT NULL,
        sender_role character varying(40) NOT NULL,
        recipient_user_id uuid NOT NULL,
        student_context_id uuid,
        subject character varying(200) NOT NULL,
        body character varying(4000) NOT NULL,
        is_flagged boolean NOT NULL,
        flag_reason character varying(500),
        sent_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_safeguarded_messages PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    CREATE INDEX ix_in_app_notifications_tenant_id_recipient_user_id_is_read_cr ON in_app_notifications (tenant_id, recipient_user_id, is_read, created_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    CREATE INDEX ix_notices_tenant_id_published_at_utc ON notices (tenant_id, published_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    CREATE INDEX ix_notification_deliveries_tenant_id_status_created_at_utc ON notification_deliveries (tenant_id, status, created_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    CREATE UNIQUE INDEX ix_notification_preferences_tenant_id_user_id_channel_category ON notification_preferences (tenant_id, user_id, channel, category);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    CREATE UNIQUE INDEX ix_notification_templates_tenant_id_code_channel_locale ON notification_templates (tenant_id, code, channel, locale);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    CREATE UNIQUE INDEX ix_push_device_tokens_tenant_id_user_id_device_token ON push_device_tokens (tenant_id, user_id, device_token);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    CREATE INDEX ix_safeguarded_messages_tenant_id_recipient_user_id_sent_at_utc ON safeguarded_messages (tenant_id, recipient_user_id, sent_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    ALTER TABLE public.in_app_notifications ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.in_app_notifications FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS in_app_notifications_tenant_isolation ON public.in_app_notifications;
    CREATE POLICY in_app_notifications_tenant_isolation ON public.in_app_notifications
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY in_app_notifications_tenant_isolation_permissive ON public.in_app_notifications
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    ALTER TABLE public.notices ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.notices FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS notices_tenant_isolation ON public.notices;
    CREATE POLICY notices_tenant_isolation ON public.notices
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY notices_tenant_isolation_permissive ON public.notices
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    ALTER TABLE public.notification_deliveries ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.notification_deliveries FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS notification_deliveries_tenant_isolation ON public.notification_deliveries;
    CREATE POLICY notification_deliveries_tenant_isolation ON public.notification_deliveries
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY notification_deliveries_tenant_isolation_permissive ON public.notification_deliveries
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    ALTER TABLE public.notification_preferences ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.notification_preferences FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS notification_preferences_tenant_isolation ON public.notification_preferences;
    CREATE POLICY notification_preferences_tenant_isolation ON public.notification_preferences
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY notification_preferences_tenant_isolation_permissive ON public.notification_preferences
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    ALTER TABLE public.notification_templates ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.notification_templates FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS notification_templates_tenant_isolation ON public.notification_templates;
    CREATE POLICY notification_templates_tenant_isolation ON public.notification_templates
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY notification_templates_tenant_isolation_permissive ON public.notification_templates
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    ALTER TABLE public.push_device_tokens ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.push_device_tokens FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS push_device_tokens_tenant_isolation ON public.push_device_tokens;
    CREATE POLICY push_device_tokens_tenant_isolation ON public.push_device_tokens
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY push_device_tokens_tenant_isolation_permissive ON public.push_device_tokens
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    ALTER TABLE public.safeguarded_messages ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.safeguarded_messages FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS safeguarded_messages_tenant_isolation ON public.safeguarded_messages;
    CREATE POLICY safeguarded_messages_tenant_isolation ON public.safeguarded_messages
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY safeguarded_messages_tenant_isolation_permissive ON public.safeguarded_messages
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_communications WHERE "migration_id" = '20261227215717_InitialCommunications') THEN
    INSERT INTO public.__ef_migrations_communications (migration_id, product_version)
    VALUES ('20261227215717_InitialCommunications', '10.0.16');
    END IF;
END $EF$;
COMMIT;



-- === Source: automation_up.sql ===
CREATE TABLE IF NOT EXISTS public.__ef_migrations_automation (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_automation PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE TABLE ai_content_drafts (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        content_type character varying(40) NOT NULL,
        prompt_summary character varying(500) NOT NULL,
        generated_content character varying(8000) NOT NULL,
        provider_model character varying(80) NOT NULL,
        status character varying(24) NOT NULL,
        requested_by_user_id uuid NOT NULL,
        reviewed_by_user_id uuid,
        created_at_utc timestamptz NOT NULL,
        reviewed_at_utc timestamptz,
        CONSTRAINT pk_ai_content_drafts PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE TABLE ai_tool_invocation_logs (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        user_id uuid NOT NULL,
        tool_name character varying(80) NOT NULL,
        allowed boolean NOT NULL,
        reason character varying(500),
        invoked_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_ai_tool_invocation_logs PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE TABLE approval_flow_templates (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        entity_type character varying(64) NOT NULL,
        steps_json jsonb NOT NULL,
        is_active boolean NOT NULL,
        CONSTRAINT pk_approval_flow_templates PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE TABLE custom_field_definitions (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        entity_type character varying(64) NOT NULL,
        field_key character varying(64) NOT NULL,
        label character varying(120) NOT NULL,
        data_type character varying(20) NOT NULL,
        is_required boolean NOT NULL,
        options_json jsonb,
        allow_export boolean NOT NULL,
        read_permission_code character varying(80),
        CONSTRAINT pk_custom_field_definitions PRIMARY KEY (id),
        CONSTRAINT ak_custom_field_definitions_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE TABLE report_export_jobs (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        report_type character varying(64) NOT NULL,
        filters_json jsonb NOT NULL,
        requested_by_user_id uuid NOT NULL,
        requires_approval boolean NOT NULL,
        approved_by_user_id uuid,
        status character varying(24) NOT NULL,
        row_count integer NOT NULL,
        watermark_text character varying(300) NOT NULL,
        output_object_key character varying(500),
        created_at_utc timestamptz NOT NULL,
        decided_at_utc timestamptz,
        completed_at_utc timestamptz,
        CONSTRAINT pk_report_export_jobs PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE TABLE workflow_definitions (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(64) NOT NULL,
        version integer NOT NULL,
        name character varying(160) NOT NULL,
        trigger_type character varying(20) NOT NULL,
        event_type_or_cron character varying(128) NOT NULL,
        conditions_json jsonb NOT NULL,
        actions_json jsonb NOT NULL,
        service_identity character varying(80) NOT NULL,
        bounded_permission_csv character varying(500) NOT NULL,
        is_active boolean NOT NULL,
        created_by_user_id uuid NOT NULL,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_workflow_definitions PRIMARY KEY (id),
        CONSTRAINT ak_workflow_definitions_tenant_id UNIQUE (tenant_id, id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE TABLE custom_field_values (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        custom_field_definition_id uuid NOT NULL,
        entity_id uuid NOT NULL,
        value_json jsonb NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_custom_field_values PRIMARY KEY (id),
        CONSTRAINT fk_custom_field_values_custom_field_definitions_tenant_id_cust FOREIGN KEY (tenant_id, custom_field_definition_id) REFERENCES custom_field_definitions (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE TABLE workflow_executions (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        workflow_definition_id uuid NOT NULL,
        workflow_version integer NOT NULL,
        trigger_ref character varying(160) NOT NULL,
        service_identity character varying(80) NOT NULL,
        status character varying(24) NOT NULL,
        retry_count integer NOT NULL,
        error_diagnostics character varying(1000),
        started_at_utc timestamptz NOT NULL,
        completed_at_utc timestamptz,
        CONSTRAINT pk_workflow_executions PRIMARY KEY (id),
        CONSTRAINT ak_workflow_executions_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_workflow_executions_workflow_definitions_tenant_id_workflow FOREIGN KEY (tenant_id, workflow_definition_id) REFERENCES workflow_definitions (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE TABLE workflow_step_executions (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        workflow_execution_id uuid NOT NULL,
        step_index integer NOT NULL,
        action_type character varying(80) NOT NULL,
        status character varying(24) NOT NULL,
        diagnostics character varying(1000),
        executed_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_workflow_step_executions PRIMARY KEY (id),
        CONSTRAINT fk_workflow_step_executions_workflow_executions_tenant_id_work FOREIGN KEY (tenant_id, workflow_execution_id) REFERENCES workflow_executions (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE INDEX ix_ai_tool_invocation_logs_tenant_id_invoked_at_utc ON ai_tool_invocation_logs (tenant_id, invoked_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE UNIQUE INDEX ix_approval_flow_templates_tenant_id_code ON approval_flow_templates (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE UNIQUE INDEX ix_custom_field_definitions_tenant_id_entity_type_field_key ON custom_field_definitions (tenant_id, entity_type, field_key);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE UNIQUE INDEX ix_custom_field_values_tenant_id_custom_field_definition_id_en ON custom_field_values (tenant_id, custom_field_definition_id, entity_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE INDEX ix_report_export_jobs_tenant_id_status_created_at_utc ON report_export_jobs (tenant_id, status, created_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE UNIQUE INDEX ix_workflow_definitions_tenant_id_code_version ON workflow_definitions (tenant_id, code, version);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE INDEX ix_workflow_executions_tenant_id_workflow_definition_id ON workflow_executions (tenant_id, workflow_definition_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    CREATE INDEX ix_workflow_step_executions_tenant_id_workflow_execution_id ON workflow_step_executions (tenant_id, workflow_execution_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    ALTER TABLE public.ai_content_drafts ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.ai_content_drafts FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS ai_content_drafts_tenant_isolation ON public.ai_content_drafts;
    CREATE POLICY ai_content_drafts_tenant_isolation ON public.ai_content_drafts
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY ai_content_drafts_tenant_isolation_permissive ON public.ai_content_drafts
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    ALTER TABLE public.ai_tool_invocation_logs ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.ai_tool_invocation_logs FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS ai_tool_invocation_logs_tenant_isolation ON public.ai_tool_invocation_logs;
    CREATE POLICY ai_tool_invocation_logs_tenant_isolation ON public.ai_tool_invocation_logs
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY ai_tool_invocation_logs_tenant_isolation_permissive ON public.ai_tool_invocation_logs
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    ALTER TABLE public.approval_flow_templates ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.approval_flow_templates FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS approval_flow_templates_tenant_isolation ON public.approval_flow_templates;
    CREATE POLICY approval_flow_templates_tenant_isolation ON public.approval_flow_templates
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY approval_flow_templates_tenant_isolation_permissive ON public.approval_flow_templates
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    ALTER TABLE public.custom_field_definitions ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.custom_field_definitions FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS custom_field_definitions_tenant_isolation ON public.custom_field_definitions;
    CREATE POLICY custom_field_definitions_tenant_isolation ON public.custom_field_definitions
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY custom_field_definitions_tenant_isolation_permissive ON public.custom_field_definitions
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    ALTER TABLE public.custom_field_values ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.custom_field_values FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS custom_field_values_tenant_isolation ON public.custom_field_values;
    CREATE POLICY custom_field_values_tenant_isolation ON public.custom_field_values
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY custom_field_values_tenant_isolation_permissive ON public.custom_field_values
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    ALTER TABLE public.report_export_jobs ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.report_export_jobs FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS report_export_jobs_tenant_isolation ON public.report_export_jobs;
    CREATE POLICY report_export_jobs_tenant_isolation ON public.report_export_jobs
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY report_export_jobs_tenant_isolation_permissive ON public.report_export_jobs
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    ALTER TABLE public.workflow_definitions ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.workflow_definitions FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS workflow_definitions_tenant_isolation ON public.workflow_definitions;
    CREATE POLICY workflow_definitions_tenant_isolation ON public.workflow_definitions
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY workflow_definitions_tenant_isolation_permissive ON public.workflow_definitions
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    ALTER TABLE public.workflow_executions ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.workflow_executions FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS workflow_executions_tenant_isolation ON public.workflow_executions;
    CREATE POLICY workflow_executions_tenant_isolation ON public.workflow_executions
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY workflow_executions_tenant_isolation_permissive ON public.workflow_executions
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    ALTER TABLE public.workflow_step_executions ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.workflow_step_executions FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS workflow_step_executions_tenant_isolation ON public.workflow_step_executions;
    CREATE POLICY workflow_step_executions_tenant_isolation ON public.workflow_step_executions
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY workflow_step_executions_tenant_isolation_permissive ON public.workflow_step_executions
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    DO $$
    BEGIN
        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educore_app') THEN
            REVOKE UPDATE, DELETE, TRUNCATE ON public.ai_tool_invocation_logs FROM educore_app;
            GRANT SELECT, INSERT ON public.ai_tool_invocation_logs TO educore_app;
        END IF;
    END
    $$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_automation WHERE "migration_id" = '20261227221238_InitialAutomation') THEN
    INSERT INTO public.__ef_migrations_automation (migration_id, product_version)
    VALUES ('20261227221238_InitialAutomation', '10.0.16');
    END IF;
END $EF$;
COMMIT;



-- === Source: verify-rls.sql ===
-- =============================================================================
-- EduCore RLS Verification Smoke Check (Run as superuser or educore_owner)
-- Confirms:
--   1. educore_app cannot bypass RLS and is not superuser.
--   2. Every tenant-owned table has relrowsecurity=true AND relforcerowsecurity=true.
--   3. audit_logs denies UPDATE/DELETE privileges to educore_app.
--   4. Missing app.tenant_id returns 0 rows (fail closed) under educore_app.
-- =============================================================================

DO $$
DECLARE
    v_super boolean;
    v_bypass boolean;
    v_rls_count integer;
    v_tbl text;
    v_has_rls boolean;
    v_force_rls boolean;
BEGIN
    SELECT rolsuper, rolbypassrls
      INTO v_super, v_bypass
      FROM pg_roles
     WHERE rolname = 'educore_app';

    IF v_super IS TRUE OR v_bypass IS TRUE THEN
        RAISE EXCEPTION 'SECURITY FAILURE: educore_app must have NOSUPERUSER and NOBYPASSRLS.';
    END IF;

    -- Verify every table containing a tenant_id column enforces ENABLE + FORCE RLS
    FOR v_tbl IN
        SELECT c.table_name
          FROM information_schema.columns c
          JOIN information_schema.tables t
            ON t.table_schema = c.table_schema
           AND t.table_name = c.table_name
         WHERE c.table_schema = 'public'
           AND t.table_type = 'BASE TABLE'
           AND c.column_name = 'tenant_id'
    LOOP
        SELECT pc.relrowsecurity, pc.relforcerowsecurity
          INTO v_has_rls, v_force_rls
          FROM pg_class pc
          JOIN pg_namespace pn ON pn.oid = pc.relnamespace
         WHERE pn.nspname = 'public'
           AND pc.relname = v_tbl;

        IF NOT COALESCE(v_has_rls, false) OR NOT COALESCE(v_force_rls, false) THEN
            RAISE EXCEPTION 'RLS FAILURE: table %.% has tenant_id column but ENABLE/FORCE RLS is missing (rls=%, force=%).',
                'public', v_tbl, v_has_rls, v_force_rls;
        END IF;
    END LOOP;

    -- Verify append-only immutability grants for educore_app (SEC-AUD-001, SEC-FIN-001, FR-AI-001)
    FOREACH v_tbl IN ARRAY ARRAY[
        'audit_logs',
        'journal_entries',
        'journal_entry_lines',
        'fee_ledger_entries',
        'payment_allocations',
        'ai_tool_invocation_logs'
    ]
    LOOP
        IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'public' AND table_name = v_tbl) THEN
            IF has_table_privilege('educore_app', format('public.%I', v_tbl), 'UPDATE')
               OR has_table_privilege('educore_app', format('public.%I', v_tbl), 'DELETE')
               OR has_table_privilege('educore_app', format('public.%I', v_tbl), 'TRUNCATE') THEN
                RAISE EXCEPTION 'IMMUTABILITY FAILURE: educore_app must NOT have UPDATE/DELETE/TRUNCATE on public.%.', v_tbl;
            END IF;
        END IF;
    END LOOP;

    -- Verify fail-closed read on tenant_isolation_probes (if exists)
    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'audit_logs') THEN
        EXECUTE 'SET LOCAL ROLE educore_app';
        PERFORM set_config('app.tenant_id', '', true);
        EXECUTE 'SELECT count(*) FROM public.audit_logs' INTO v_rls_count;
        EXECUTE 'RESET ROLE';
        IF v_rls_count <> 0 THEN
            RAISE EXCEPTION 'FAIL-CLOSED FAILURE: expected 0 rows with empty app.tenant_id, got %.', v_rls_count;
        END IF;
    END IF;

    RAISE NOTICE 'EduCore RLS verification PASSED.';
END
$$;

