START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228211829_AddFeatureCatalogAndOverrides') THEN
    ALTER TABLE subscription_plans ADD annual_price numeric(19,4) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228211829_AddFeatureCatalogAndOverrides') THEN
    ALTER TABLE subscription_plans ADD monthly_price numeric(19,4) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228211829_AddFeatureCatalogAndOverrides') THEN
    ALTER TABLE plan_features ADD limit_value bigint;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228211829_AddFeatureCatalogAndOverrides') THEN
    CREATE TABLE feature_catalog (
        key character varying(100) NOT NULL,
        module_name character varying(120) NOT NULL,
        display_name character varying(160) NOT NULL,
        category character varying(64) NOT NULL,
        is_metered boolean NOT NULL,
        meter_unit character varying(64),
        sort_order integer NOT NULL,
        CONSTRAINT pk_feature_catalog PRIMARY KEY (key)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228211829_AddFeatureCatalogAndOverrides') THEN
    CREATE TABLE tenant_feature_overrides (
        tenant_id uuid NOT NULL,
        feature_key character varying(100) NOT NULL,
        is_enabled boolean NOT NULL,
        limit_value bigint,
        source character varying(48) NOT NULL,
        expires_at_utc timestamptz,
        reason character varying(500),
        updated_by_user_id uuid NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_tenant_feature_overrides PRIMARY KEY (tenant_id, feature_key),
        CONSTRAINT fk_tenant_feature_overrides_feature_catalog_feature_key FOREIGN KEY (feature_key) REFERENCES feature_catalog (key) ON DELETE RESTRICT,
        CONSTRAINT fk_tenant_feature_overrides_tenants_tenant_id FOREIGN KEY (tenant_id) REFERENCES tenants (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228211829_AddFeatureCatalogAndOverrides') THEN
    CREATE INDEX ix_tenant_feature_overrides_feature_key ON tenant_feature_overrides (feature_key);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228211829_AddFeatureCatalogAndOverrides') THEN
    CREATE INDEX ix_tenant_feature_overrides_tenant_id_expires_at_utc ON tenant_feature_overrides (tenant_id, expires_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228211829_AddFeatureCatalogAndOverrides') THEN
    UPDATE public.subscription_plans
       SET monthly_price = price_amount,
           annual_price = CASE WHEN annual_price = 0 THEN price_amount * 10 ELSE annual_price END
     WHERE monthly_price = 0 AND price_amount > 0;

    ALTER TABLE public.tenant_feature_overrides ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.tenant_feature_overrides FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS tenant_feature_overrides_isolation ON public.tenant_feature_overrides;
    CREATE POLICY tenant_feature_overrides_isolation ON public.tenant_feature_overrides
        USING (
            tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid
            OR current_setting('app.platform_scope', true) = 'true'
        )
        WITH CHECK (
            tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid
            OR current_setting('app.platform_scope', true) = 'true'
        );

    DO $$
    BEGIN
        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educore_app') THEN
            GRANT SELECT ON TABLE public.feature_catalog TO educore_app;
            GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE public.tenant_feature_overrides TO educore_app;
        END IF;
    END
    $$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_platform WHERE "migration_id" = '20261228211829_AddFeatureCatalogAndOverrides') THEN
    INSERT INTO public.__ef_migrations_platform (migration_id, product_version)
    VALUES ('20261228211829_AddFeatureCatalogAndOverrides', '10.0.16');
    END IF;
END $EF$;
COMMIT;

