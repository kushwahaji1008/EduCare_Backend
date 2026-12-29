-- V002: PlatformDbContext + IdentityDbContext (idempotent EF Core script)


-- === Source: platform_up.sql ===
CREATE TABLE IF NOT EXISTS public.__ef_migrations_platform (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_platform PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE TABLE subscription_addons (
        id uuid NOT NULL,
        code character varying(64) NOT NULL,
        name character varying(120) NOT NULL,
        feature_key character varying(120) NOT NULL,
        price_amount numeric(19,4) NOT NULL,
        currency character varying(3) NOT NULL,
        is_active boolean NOT NULL,
        CONSTRAINT pk_subscription_addons PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE TABLE subscription_plans (
        id uuid NOT NULL,
        code character varying(64) NOT NULL,
        name character varying(120) NOT NULL,
        description character varying(500) NOT NULL,
        billing_interval character varying(32) NOT NULL,
        price_amount numeric(19,4) NOT NULL,
        currency character varying(3) NOT NULL,
        trial_days integer NOT NULL,
        max_branches integer NOT NULL,
        max_students integer NOT NULL,
        max_employees integer NOT NULL,
        max_storage_mb integer NOT NULL,
        is_active boolean NOT NULL,
        is_public boolean NOT NULL,
        created_at_utc timestamptz NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_subscription_plans PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE TABLE tenants (
        id uuid NOT NULL,
        slug character varying(80) NOT NULL,
        name character varying(200) NOT NULL,
        institution_type character varying(32) NOT NULL,
        contact_email character varying(256) NOT NULL,
        email_verified_at_utc timestamptz,
        status character varying(32) NOT NULL,
        default_timezone character varying(64) NOT NULL,
        default_currency character varying(3) NOT NULL,
        locale character varying(16) NOT NULL,
        created_at_utc timestamptz NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_tenants PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE TABLE plan_features (
        id uuid NOT NULL,
        plan_id uuid NOT NULL,
        feature_key character varying(120) NOT NULL,
        is_enabled boolean NOT NULL,
        CONSTRAINT pk_plan_features PRIMARY KEY (id),
        CONSTRAINT fk_plan_features_subscription_plans_plan_id FOREIGN KEY (plan_id) REFERENCES subscription_plans (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE TABLE branches (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(160) NOT NULL,
        address_line character varying(300),
        city character varying(100),
        state character varying(100),
        country_code character varying(2) NOT NULL,
        timezone_id character varying(64) NOT NULL,
        is_primary boolean NOT NULL,
        is_active boolean NOT NULL,
        created_at_utc timestamptz NOT NULL,
        created_by character varying(128) NOT NULL,
        updated_at_utc timestamptz,
        updated_by character varying(128),
        CONSTRAINT pk_branches PRIMARY KEY (id),
        CONSTRAINT ak_branches_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_branches_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE TABLE data_export_jobs (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        requested_by_user_id uuid NOT NULL,
        export_type character varying(64) NOT NULL,
        status character varying(32) NOT NULL,
        storage_object_key character varying(512),
        requested_at_utc timestamptz NOT NULL,
        completed_at_utc timestamptz,
        error_message character varying(1000),
        CONSTRAINT pk_data_export_jobs PRIMARY KEY (id),
        CONSTRAINT fk_data_export_jobs_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE TABLE feature_entitlements (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        feature_key character varying(120) NOT NULL,
        is_enabled boolean NOT NULL,
        source character varying(32) NOT NULL,
        expires_at_utc timestamptz,
        CONSTRAINT pk_feature_entitlements PRIMARY KEY (id),
        CONSTRAINT fk_feature_entitlements_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE TABLE tenant_offboarding_requests (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        requested_by_user_id uuid NOT NULL,
        reason character varying(1000) NOT NULL,
        status character varying(32) NOT NULL,
        export_job_id uuid,
        requested_at_utc timestamptz NOT NULL,
        approved_by_user_id uuid,
        approved_at_utc timestamptz,
        scheduled_deletion_after_utc timestamptz,
        CONSTRAINT pk_tenant_offboarding_requests PRIMARY KEY (id),
        CONSTRAINT fk_tenant_offboarding_requests_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE TABLE tenant_onboarding_steps (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        step_key character varying(80) NOT NULL,
        title character varying(200) NOT NULL,
        sort_order integer NOT NULL,
        is_completed boolean NOT NULL,
        completed_at_utc timestamptz,
        completed_by_user_id uuid,
        CONSTRAINT pk_tenant_onboarding_steps PRIMARY KEY (id),
        CONSTRAINT fk_tenant_onboarding_steps_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE TABLE tenant_settings (
        tenant_id uuid NOT NULL,
        branding_display_name character varying(200) NOT NULL,
        support_email character varying(256),
        support_phone character varying(32),
        working_days_mask integer NOT NULL,
        academic_year_start_month integer NOT NULL,
        date_format character varying(32) NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_tenant_settings PRIMARY KEY (tenant_id),
        CONSTRAINT fk_tenant_settings_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE TABLE tenant_subscriptions (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        plan_id uuid NOT NULL,
        status character varying(32) NOT NULL,
        started_at_utc timestamptz NOT NULL,
        trial_ends_at_utc timestamptz,
        current_period_start_utc timestamptz NOT NULL,
        current_period_end_utc timestamptz NOT NULL,
        grace_period_ends_at_utc timestamptz,
        cancelled_at_utc timestamptz,
        cancel_reason character varying(500),
        auto_renew boolean NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_tenant_subscriptions PRIMARY KEY (id),
        CONSTRAINT ak_tenant_subscriptions_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_tenant_subscriptions_subscription_plans_plan_id FOREIGN KEY (plan_id) REFERENCES subscription_plans (id) ON DELETE RESTRICT,
        CONSTRAINT fk_tenant_subscriptions_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE TABLE tenant_usage (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        metric_key character varying(80) NOT NULL,
        current_value bigint NOT NULL,
        limit_value bigint NOT NULL,
        measured_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_tenant_usage PRIMARY KEY (id),
        CONSTRAINT fk_tenant_usage_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE TABLE tenant_invitations (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid,
        email character varying(256) NOT NULL,
        role_code character varying(64) NOT NULL,
        token_hash character varying(128) NOT NULL,
        invited_by_user_id uuid NOT NULL,
        created_at_utc timestamptz NOT NULL,
        expires_at_utc timestamptz NOT NULL,
        accepted_at_utc timestamptz,
        revoked_at_utc timestamptz,
        CONSTRAINT pk_tenant_invitations PRIMARY KEY (id),
        CONSTRAINT fk_tenant_invitations_branches_tenant_id_branch_id FOREIGN KEY (tenant_id, branch_id) REFERENCES branches (tenant_id, id) ON DELETE RESTRICT,
        CONSTRAINT fk_tenant_invitations_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE TABLE subscription_invoices (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        subscription_id uuid NOT NULL,
        invoice_number character varying(64) NOT NULL,
        currency character varying(3) NOT NULL,
        subtotal_amount numeric(19,4) NOT NULL,
        tax_amount numeric(19,4) NOT NULL,
        total_amount numeric(19,4) NOT NULL,
        status character varying(32) NOT NULL,
        period_start_utc timestamptz NOT NULL,
        period_end_utc timestamptz NOT NULL,
        issued_at_utc timestamptz NOT NULL,
        due_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_subscription_invoices PRIMARY KEY (id),
        CONSTRAINT fk_subscription_invoices_tenant_subscriptions_tenant_id_subscr FOREIGN KEY (tenant_id, subscription_id) REFERENCES tenant_subscriptions (tenant_id, id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE UNIQUE INDEX ix_branches_tenant_id_code ON branches (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE INDEX ix_data_export_jobs_tenant_id_requested_at_utc ON data_export_jobs (tenant_id, requested_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE UNIQUE INDEX ix_feature_entitlements_tenant_id_feature_key ON feature_entitlements (tenant_id, feature_key);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE UNIQUE INDEX ix_plan_features_plan_id_feature_key ON plan_features (plan_id, feature_key);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE UNIQUE INDEX ix_subscription_addons_code ON subscription_addons (code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE UNIQUE INDEX ix_subscription_invoices_invoice_number ON subscription_invoices (invoice_number);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE INDEX ix_subscription_invoices_tenant_id_issued_at_utc ON subscription_invoices (tenant_id, issued_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE INDEX ix_subscription_invoices_tenant_id_subscription_id ON subscription_invoices (tenant_id, subscription_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE UNIQUE INDEX ix_subscription_plans_code ON subscription_plans (code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE INDEX ix_tenant_invitations_tenant_id_branch_id ON tenant_invitations (tenant_id, branch_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE INDEX ix_tenant_invitations_tenant_id_email ON tenant_invitations (tenant_id, email);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE UNIQUE INDEX ix_tenant_invitations_token_hash ON tenant_invitations (token_hash);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE INDEX ix_tenant_offboarding_requests_tenant_id_status ON tenant_offboarding_requests (tenant_id, status);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE UNIQUE INDEX ix_tenant_onboarding_steps_tenant_id_step_key ON tenant_onboarding_steps (tenant_id, step_key);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE INDEX ix_tenant_subscriptions_plan_id ON tenant_subscriptions (plan_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE INDEX ix_tenant_subscriptions_tenant_id_status ON tenant_subscriptions (tenant_id, status);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE UNIQUE INDEX ix_tenant_usage_tenant_id_metric_key ON tenant_usage (tenant_id, metric_key);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    CREATE UNIQUE INDEX ix_tenants_slug ON tenants (slug);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    ALTER TABLE public.tenants ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.tenants FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS tenants_self_or_platform ON public.tenants;
    CREATE POLICY tenants_self_or_platform ON public.tenants
        FOR ALL
        USING (
            id = NULLIF(current_setting('app.tenant_id', true), '')::uuid
            OR current_setting('app.platform_scope', true) = 'true'
        )
        WITH CHECK (
            id = NULLIF(current_setting('app.tenant_id', true), '')::uuid
            OR current_setting('app.platform_scope', true) = 'true'
        );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    ALTER TABLE public.tenant_settings ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.tenant_settings FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS tenant_settings_tenant_isolation ON public.tenant_settings;
    CREATE POLICY tenant_settings_tenant_isolation ON public.tenant_settings
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY tenant_settings_tenant_isolation_permissive ON public.tenant_settings
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    ALTER TABLE public.branches ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.branches FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS branches_tenant_isolation ON public.branches;
    CREATE POLICY branches_tenant_isolation ON public.branches
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY branches_tenant_isolation_permissive ON public.branches
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    ALTER TABLE public.tenant_onboarding_steps ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.tenant_onboarding_steps FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS tenant_onboarding_steps_tenant_isolation ON public.tenant_onboarding_steps;
    CREATE POLICY tenant_onboarding_steps_tenant_isolation ON public.tenant_onboarding_steps
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY tenant_onboarding_steps_tenant_isolation_permissive ON public.tenant_onboarding_steps
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    ALTER TABLE public.tenant_subscriptions ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.tenant_subscriptions FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS tenant_subscriptions_tenant_isolation ON public.tenant_subscriptions;
    CREATE POLICY tenant_subscriptions_tenant_isolation ON public.tenant_subscriptions
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY tenant_subscriptions_tenant_isolation_permissive ON public.tenant_subscriptions
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    ALTER TABLE public.feature_entitlements ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.feature_entitlements FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS feature_entitlements_tenant_isolation ON public.feature_entitlements;
    CREATE POLICY feature_entitlements_tenant_isolation ON public.feature_entitlements
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY feature_entitlements_tenant_isolation_permissive ON public.feature_entitlements
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    ALTER TABLE public.tenant_usage ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.tenant_usage FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS tenant_usage_tenant_isolation ON public.tenant_usage;
    CREATE POLICY tenant_usage_tenant_isolation ON public.tenant_usage
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY tenant_usage_tenant_isolation_permissive ON public.tenant_usage
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    ALTER TABLE public.subscription_invoices ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.subscription_invoices FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS subscription_invoices_tenant_isolation ON public.subscription_invoices;
    CREATE POLICY subscription_invoices_tenant_isolation ON public.subscription_invoices
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY subscription_invoices_tenant_isolation_permissive ON public.subscription_invoices
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    ALTER TABLE public.tenant_invitations ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.tenant_invitations FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS tenant_invitations_tenant_isolation ON public.tenant_invitations;
    CREATE POLICY tenant_invitations_tenant_isolation ON public.tenant_invitations
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY tenant_invitations_tenant_isolation_permissive ON public.tenant_invitations
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    ALTER TABLE public.tenant_offboarding_requests ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.tenant_offboarding_requests FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS tenant_offboarding_requests_tenant_isolation ON public.tenant_offboarding_requests;
    CREATE POLICY tenant_offboarding_requests_tenant_isolation ON public.tenant_offboarding_requests
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY tenant_offboarding_requests_tenant_isolation_permissive ON public.tenant_offboarding_requests
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    ALTER TABLE public.data_export_jobs ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.data_export_jobs FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS data_export_jobs_tenant_isolation ON public.data_export_jobs;
    CREATE POLICY data_export_jobs_tenant_isolation ON public.data_export_jobs
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY data_export_jobs_tenant_isolation_permissive ON public.data_export_jobs
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227210334_InitialPlatform') THEN
    INSERT INTO public.__ef_migrations_platform (migration_id, product_version)
    VALUES ('20261227210334_InitialPlatform', '10.0.16');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227211603_R2OrgExtensions') THEN
    CREATE TABLE admission_number_sequences (
        tenant_id uuid NOT NULL,
        prefix character varying(24) NOT NULL,
        next_number integer NOT NULL,
        padding_digits integer NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_admission_number_sequences PRIMARY KEY (tenant_id),
        CONSTRAINT fk_admission_number_sequences_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227211603_R2OrgExtensions') THEN
    CREATE TABLE institution_holidays (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        branch_id uuid,
        name character varying(160) NOT NULL,
        date date NOT NULL,
        is_optional boolean NOT NULL,
        description character varying(500),
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_institution_holidays PRIMARY KEY (id),
        CONSTRAINT fk_institution_holidays_branches_tenant_id_branch_id FOREIGN KEY (tenant_id, branch_id) REFERENCES branches (tenant_id, id) ON DELETE RESTRICT,
        CONSTRAINT fk_institution_holidays_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227211603_R2OrgExtensions') THEN
    CREATE TABLE tenant_domains (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        hostname character varying(253) NOT NULL,
        verification_token_hash character varying(128) NOT NULL,
        status character varying(32) NOT NULL,
        is_primary boolean NOT NULL,
        created_at_utc timestamptz NOT NULL,
        verified_at_utc timestamptz,
        CONSTRAINT pk_tenant_domains PRIMARY KEY (id),
        CONSTRAINT fk_tenant_domains_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227211603_R2OrgExtensions') THEN
    CREATE TABLE tenant_templates (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        template_key character varying(80) NOT NULL,
        channel character varying(32) NOT NULL,
        locale character varying(16) NOT NULL,
        subject character varying(200) NOT NULL,
        body character varying(8000) NOT NULL,
        is_active boolean NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_tenant_templates PRIMARY KEY (id),
        CONSTRAINT fk_tenant_templates_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227211603_R2OrgExtensions') THEN
    CREATE INDEX ix_institution_holidays_tenant_id_branch_id ON institution_holidays (tenant_id, branch_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227211603_R2OrgExtensions') THEN
    CREATE INDEX ix_institution_holidays_tenant_id_date ON institution_holidays (tenant_id, date);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227211603_R2OrgExtensions') THEN
    CREATE UNIQUE INDEX ix_tenant_domains_hostname ON tenant_domains (hostname);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227211603_R2OrgExtensions') THEN
    CREATE INDEX ix_tenant_domains_tenant_id_is_primary ON tenant_domains (tenant_id, is_primary);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227211603_R2OrgExtensions') THEN
    CREATE UNIQUE INDEX ix_tenant_templates_tenant_id_template_key_channel_locale ON tenant_templates (tenant_id, template_key, channel, locale);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227211603_R2OrgExtensions') THEN
    ALTER TABLE public.tenant_domains ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.tenant_domains FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS tenant_domains_tenant_isolation ON public.tenant_domains;
    CREATE POLICY tenant_domains_tenant_isolation ON public.tenant_domains
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY tenant_domains_tenant_isolation_permissive ON public.tenant_domains
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227211603_R2OrgExtensions') THEN
    ALTER TABLE public.institution_holidays ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.institution_holidays FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS institution_holidays_tenant_isolation ON public.institution_holidays;
    CREATE POLICY institution_holidays_tenant_isolation ON public.institution_holidays
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY institution_holidays_tenant_isolation_permissive ON public.institution_holidays
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227211603_R2OrgExtensions') THEN
    ALTER TABLE public.tenant_templates ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.tenant_templates FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS tenant_templates_tenant_isolation ON public.tenant_templates;
    CREATE POLICY tenant_templates_tenant_isolation ON public.tenant_templates
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY tenant_templates_tenant_isolation_permissive ON public.tenant_templates
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227211603_R2OrgExtensions') THEN
    ALTER TABLE public.admission_number_sequences ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.admission_number_sequences FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS admission_number_sequences_tenant_isolation ON public.admission_number_sequences;
    CREATE POLICY admission_number_sequences_tenant_isolation ON public.admission_number_sequences
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY admission_number_sequences_tenant_isolation_permissive ON public.admission_number_sequences
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261227211603_R2OrgExtensions') THEN
    INSERT INTO public.__ef_migrations_platform (migration_id, product_version)
    VALUES ('20261227211603_R2OrgExtensions', '10.0.16');
    END IF;
END $EF$;
COMMIT;



-- === Source: identity_up.sql ===
CREATE TABLE IF NOT EXISTS public.__ef_migrations_identity (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_identity PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE TABLE permissions (
        id uuid NOT NULL,
        code character varying(120) NOT NULL,
        module character varying(64) NOT NULL,
        description character varying(400) NOT NULL,
        CONSTRAINT pk_permissions PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE TABLE roles (
        id uuid NOT NULL,
        tenant_id uuid,
        code character varying(64) NOT NULL,
        name character varying(120) NOT NULL,
        description character varying(400) NOT NULL,
        is_system boolean NOT NULL,
        is_privileged boolean NOT NULL,
        created_at_utc timestamptz NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_roles PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE TABLE security_policies (
        tenant_id uuid NOT NULL,
        require_mfa_for_privileged_roles boolean NOT NULL,
        require_mfa_for_all_users boolean NOT NULL,
        session_idle_timeout_minutes integer NOT NULL,
        session_max_lifetime_hours integer NOT NULL,
        max_failed_login_attempts integer NOT NULL,
        lockout_duration_minutes integer NOT NULL,
        step_up_window_minutes integer NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_security_policies PRIMARY KEY (tenant_id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE TABLE users (
        id uuid NOT NULL,
        email character varying(256) NOT NULL,
        normalized_email character varying(256) NOT NULL,
        full_name character varying(160) NOT NULL,
        phone character varying(32),
        password_hash character varying(512) NOT NULL,
        is_email_verified boolean NOT NULL,
        email_verified_at_utc timestamptz,
        is_active boolean NOT NULL,
        is_platform_super_admin boolean NOT NULL,
        is_platform_support_agent boolean NOT NULL,
        failed_login_count integer NOT NULL,
        lockout_ends_at_utc timestamptz,
        last_login_at_utc timestamptz,
        created_at_utc timestamptz NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_users PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE TABLE role_permissions (
        role_id uuid NOT NULL,
        permission_id uuid NOT NULL,
        CONSTRAINT pk_role_permissions PRIMARY KEY (role_id, permission_id),
        CONSTRAINT fk_role_permissions_permissions_permission_id FOREIGN KEY (permission_id) REFERENCES permissions (id) ON DELETE CASCADE,
        CONSTRAINT fk_role_permissions_roles_role_id FOREIGN KEY (role_id) REFERENCES roles (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE TABLE email_verification_tokens (
        id uuid NOT NULL,
        user_id uuid NOT NULL,
        tenant_id uuid,
        token_hash character varying(128) NOT NULL,
        expires_at_utc timestamptz NOT NULL,
        used_at_utc timestamptz,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_email_verification_tokens PRIMARY KEY (id),
        CONSTRAINT fk_email_verification_tokens_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE TABLE password_reset_tokens (
        id uuid NOT NULL,
        user_id uuid NOT NULL,
        token_hash character varying(128) NOT NULL,
        expires_at_utc timestamptz NOT NULL,
        used_at_utc timestamptz,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_password_reset_tokens PRIMARY KEY (id),
        CONSTRAINT fk_password_reset_tokens_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE TABLE user_mfa_methods (
        id uuid NOT NULL,
        user_id uuid NOT NULL,
        method_type character varying(32) NOT NULL,
        encrypted_secret character varying(1024) NOT NULL,
        is_verified boolean NOT NULL,
        is_enabled boolean NOT NULL,
        last_used_time_step bigint,
        verified_at_utc timestamptz,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_user_mfa_methods PRIMARY KEY (id),
        CONSTRAINT fk_user_mfa_methods_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE TABLE user_mfa_recovery_codes (
        id uuid NOT NULL,
        user_id uuid NOT NULL,
        code_hash character varying(128) NOT NULL,
        used_at_utc timestamptz,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_user_mfa_recovery_codes PRIMARY KEY (id),
        CONSTRAINT fk_user_mfa_recovery_codes_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE TABLE user_sessions (
        id uuid NOT NULL,
        user_id uuid NOT NULL,
        session_token_hash character varying(128) NOT NULL,
        active_tenant_id uuid,
        active_branch_id uuid,
        is_platform_mode boolean NOT NULL,
        mfa_verified boolean NOT NULL,
        mfa_setup_required boolean NOT NULL,
        last_step_up_at_utc timestamptz,
        device_label character varying(160) NOT NULL,
        user_agent_hash character varying(128),
        ip_address_hash character varying(128),
        created_at_utc timestamptz NOT NULL,
        last_seen_at_utc timestamptz NOT NULL,
        expires_at_utc timestamptz NOT NULL,
        revoked_at_utc timestamptz,
        revoked_reason character varying(200),
        CONSTRAINT pk_user_sessions PRIMARY KEY (id),
        CONSTRAINT fk_user_sessions_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE TABLE user_tenant_memberships (
        id uuid NOT NULL,
        user_id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        is_active boolean NOT NULL,
        is_default boolean NOT NULL,
        joined_at_utc timestamptz NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_user_tenant_memberships PRIMARY KEY (id),
        CONSTRAINT ak_memberships_tenant_id UNIQUE (tenant_id, id),
        CONSTRAINT fk_user_tenant_memberships_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE TABLE refresh_tokens (
        id uuid NOT NULL,
        session_id uuid NOT NULL,
        user_id uuid NOT NULL,
        family_id uuid NOT NULL,
        token_hash character varying(128) NOT NULL,
        expires_at_utc timestamptz NOT NULL,
        consumed_at_utc timestamptz,
        replaced_by_token_id uuid,
        revoked_at_utc timestamptz,
        revoked_reason character varying(200),
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_refresh_tokens PRIMARY KEY (id),
        CONSTRAINT fk_refresh_tokens_user_sessions_session_id FOREIGN KEY (session_id) REFERENCES user_sessions (id) ON DELETE CASCADE,
        CONSTRAINT fk_refresh_tokens_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE TABLE user_branch_access (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        membership_id uuid NOT NULL,
        branch_id uuid,
        is_all_branches boolean NOT NULL,
        granted_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_user_branch_access PRIMARY KEY (id),
        CONSTRAINT fk_user_branch_access_user_tenant_memberships_tenant_id_member FOREIGN KEY (tenant_id, membership_id) REFERENCES user_tenant_memberships (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE TABLE user_roles (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        membership_id uuid NOT NULL,
        role_id uuid NOT NULL,
        assigned_at_utc timestamptz NOT NULL,
        assigned_by_user_id uuid,
        CONSTRAINT pk_user_roles PRIMARY KEY (id),
        CONSTRAINT fk_user_roles_roles_role_id FOREIGN KEY (role_id) REFERENCES roles (id) ON DELETE RESTRICT,
        CONSTRAINT fk_user_roles_user_tenant_memberships_tenant_id_membership_id FOREIGN KEY (tenant_id, membership_id) REFERENCES user_tenant_memberships (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE UNIQUE INDEX ix_email_verification_tokens_token_hash ON email_verification_tokens (token_hash);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE INDEX ix_email_verification_tokens_user_id ON email_verification_tokens (user_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE UNIQUE INDEX ix_password_reset_tokens_token_hash ON password_reset_tokens (token_hash);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE INDEX ix_password_reset_tokens_user_id ON password_reset_tokens (user_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE UNIQUE INDEX ix_permissions_code ON permissions (code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE INDEX ix_refresh_tokens_family_id ON refresh_tokens (family_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE INDEX ix_refresh_tokens_session_id ON refresh_tokens (session_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE UNIQUE INDEX ix_refresh_tokens_token_hash ON refresh_tokens (token_hash);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE INDEX ix_refresh_tokens_user_id ON refresh_tokens (user_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE INDEX ix_role_permissions_permission_id ON role_permissions (permission_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE UNIQUE INDEX ix_roles_tenant_id_code ON roles (tenant_id, code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE UNIQUE INDEX ux_roles_system_code ON roles (code) WHERE tenant_id IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE INDEX ix_user_branch_access_tenant_id_membership_id_branch_id ON user_branch_access (tenant_id, membership_id, branch_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE UNIQUE INDEX ix_user_mfa_methods_user_id_method_type ON user_mfa_methods (user_id, method_type);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE UNIQUE INDEX ix_user_mfa_recovery_codes_user_id_code_hash ON user_mfa_recovery_codes (user_id, code_hash);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE INDEX ix_user_roles_role_id ON user_roles (role_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE UNIQUE INDEX ix_user_roles_tenant_id_membership_id_role_id ON user_roles (tenant_id, membership_id, role_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE UNIQUE INDEX ix_user_sessions_session_token_hash ON user_sessions (session_token_hash);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE INDEX ix_user_sessions_user_id_revoked_at_utc ON user_sessions (user_id, revoked_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE INDEX ix_user_tenant_memberships_tenant_id_is_active ON user_tenant_memberships (tenant_id, is_active);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE UNIQUE INDEX ix_user_tenant_memberships_user_id_tenant_id ON user_tenant_memberships (user_id, tenant_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    CREATE UNIQUE INDEX ix_users_normalized_email ON users (normalized_email);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    ALTER TABLE public.user_tenant_memberships ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.user_tenant_memberships FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS user_tenant_memberships_tenant_or_self ON public.user_tenant_memberships;
    CREATE POLICY user_tenant_memberships_tenant_or_self ON public.user_tenant_memberships
        FOR ALL
        USING (
            tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid
            OR user_id = NULLIF(current_setting('app.user_id', true), '')::uuid
            OR current_setting('app.platform_scope', true) = 'true'
        )
        WITH CHECK (
            tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid
            OR current_setting('app.platform_scope', true) = 'true'
        );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    ALTER TABLE public.roles ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.roles FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS roles_read_scope ON public.roles;
    DROP POLICY IF EXISTS roles_write_scope ON public.roles;
    CREATE POLICY roles_read_scope ON public.roles
        FOR SELECT
        USING (
            tenant_id IS NULL
            OR tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid
            OR current_setting('app.platform_scope', true) = 'true'
        );
    CREATE POLICY roles_write_scope ON public.roles
        FOR ALL
        USING (
            (tenant_id IS NOT NULL AND tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
            OR current_setting('app.platform_scope', true) = 'true'
        )
        WITH CHECK (
            (tenant_id IS NOT NULL AND tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
            OR current_setting('app.platform_scope', true) = 'true'
        );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    ALTER TABLE public.user_roles ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.user_roles FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS user_roles_tenant_isolation ON public.user_roles;
    CREATE POLICY user_roles_tenant_isolation ON public.user_roles
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY user_roles_tenant_isolation_permissive ON public.user_roles
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    ALTER TABLE public.user_branch_access ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.user_branch_access FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS user_branch_access_tenant_isolation ON public.user_branch_access;
    CREATE POLICY user_branch_access_tenant_isolation ON public.user_branch_access
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY user_branch_access_tenant_isolation_permissive ON public.user_branch_access
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    ALTER TABLE public.security_policies ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.security_policies FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS security_policies_tenant_isolation ON public.security_policies;
    CREATE POLICY security_policies_tenant_isolation ON public.security_policies
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY security_policies_tenant_isolation_permissive ON public.security_policies
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    ALTER TABLE public.email_verification_tokens ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.email_verification_tokens FORCE ROW LEVEL SECURITY;
    CREATE POLICY email_verification_tokens_scope ON public.email_verification_tokens
        FOR ALL
        USING (
            (tenant_id IS NOT NULL AND tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
            OR current_setting('app.platform_scope', true) = 'true'
        )
        WITH CHECK (
            (tenant_id IS NOT NULL AND tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
            OR current_setting('app.platform_scope', true) = 'true'
        );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261227210344_InitialIdentity') THEN
    INSERT INTO public.__ef_migrations_identity (migration_id, product_version)
    VALUES ('20261227210344_InitialIdentity', '10.0.16');
    END IF;
END $EF$;
COMMIT;


