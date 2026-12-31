START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228212856_AddDevOpsSalesCompliance') THEN
    CREATE TABLE platform_feature_flags (
        key character varying(100) NOT NULL,
        display_name character varying(160) NOT NULL,
        description character varying(500) NOT NULL,
        is_enabled boolean NOT NULL,
        rollout_percent integer NOT NULL,
        environment character varying(32) NOT NULL,
        updated_by_user_id uuid NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_platform_feature_flags PRIMARY KEY (key)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228212856_AddDevOpsSalesCompliance') THEN
    CREATE TABLE platform_partners (
        id uuid NOT NULL,
        code character varying(40) NOT NULL,
        name character varying(160) NOT NULL,
        partner_type character varying(32) NOT NULL,
        contact_name character varying(120) NOT NULL,
        contact_email character varying(256) NOT NULL,
        commission_rate_percent numeric(19,4) NOT NULL,
        status character varying(32) NOT NULL,
        approved_by_user_id uuid,
        approved_at_utc timestamptz,
        created_by_user_id uuid NOT NULL,
        created_at_utc timestamptz NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_platform_partners PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228212856_AddDevOpsSalesCompliance') THEN
    CREATE TABLE platform_partner_commissions (
        id uuid NOT NULL,
        partner_id uuid NOT NULL,
        trial_lead_id uuid,
        entry_type character varying(24) NOT NULL,
        period_label character varying(32) NOT NULL,
        basis_amount numeric(19,4) NOT NULL,
        rate_percent numeric(19,4) NOT NULL,
        commission_amount numeric(19,4) NOT NULL,
        currency character varying(3) NOT NULL,
        reference character varying(160),
        recorded_by_user_id uuid NOT NULL,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_platform_partner_commissions PRIMARY KEY (id),
        CONSTRAINT fk_platform_partner_commissions_platform_partners_partner_id FOREIGN KEY (partner_id) REFERENCES platform_partners (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228212856_AddDevOpsSalesCompliance') THEN
    CREATE TABLE platform_trial_leads (
        id uuid NOT NULL,
        institution_name character varying(200) NOT NULL,
        contact_name character varying(120) NOT NULL,
        contact_email character varying(256) NOT NULL,
        phone character varying(32),
        desired_plan_code character varying(64) NOT NULL,
        stage character varying(32) NOT NULL,
        assigned_sales_user_id uuid NOT NULL,
        partner_id uuid,
        linked_tenant_id uuid,
        trial_ends_at_utc timestamptz,
        estimated_monthly_value numeric(19,4) NOT NULL,
        notes character varying(1000),
        created_at_utc timestamptz NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_platform_trial_leads PRIMARY KEY (id),
        CONSTRAINT fk_platform_trial_leads_platform_partners_partner_id FOREIGN KEY (partner_id) REFERENCES platform_partners (id) ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228212856_AddDevOpsSalesCompliance') THEN
    CREATE INDEX ix_platform_partner_commissions_partner_id_period_label ON platform_partner_commissions (partner_id, period_label);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228212856_AddDevOpsSalesCompliance') THEN
    CREATE UNIQUE INDEX ix_platform_partners_code ON platform_partners (code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228212856_AddDevOpsSalesCompliance') THEN
    CREATE INDEX ix_platform_partners_status ON platform_partners (status);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228212856_AddDevOpsSalesCompliance') THEN
    CREATE INDEX ix_platform_trial_leads_assigned_sales_user_id_stage ON platform_trial_leads (assigned_sales_user_id, stage);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228212856_AddDevOpsSalesCompliance') THEN
    CREATE INDEX ix_platform_trial_leads_partner_id ON platform_trial_leads (partner_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228212856_AddDevOpsSalesCompliance') THEN
    ALTER TABLE public.platform_feature_flags
        ADD CONSTRAINT ck_platform_feature_flags_rollout CHECK (rollout_percent BETWEEN 0 AND 100);
    ALTER TABLE public.platform_partners
        ADD CONSTRAINT ck_platform_partners_rate CHECK (commission_rate_percent BETWEEN 0 AND 50);
    ALTER TABLE public.platform_partner_commissions
        ADD CONSTRAINT ck_platform_partner_commissions_nonneg CHECK (commission_amount >= 0 AND basis_amount >= 0);

    DO $$
    BEGIN
        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
            GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE
                public.platform_feature_flags,
                public.platform_partners,
                public.platform_trial_leads
                TO educare_app;
            GRANT SELECT, INSERT ON TABLE public.platform_partner_commissions TO educare_app;
            REVOKE UPDATE, DELETE, TRUNCATE ON TABLE public.platform_partner_commissions FROM educare_app;
        END IF;
    END
    $$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228212856_AddDevOpsSalesCompliance') THEN
    INSERT INTO public.__ef_migrations_platform (migration_id, product_version)
    VALUES ('20261228212856_AddDevOpsSalesCompliance', '10.0.16');
    END IF;
END $EF$;
COMMIT;

