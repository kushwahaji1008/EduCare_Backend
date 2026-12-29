START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261228162827_AddTenantDatabaseRoutes') THEN
    CREATE TABLE tenant_database_routes (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        workload character varying(32) NOT NULL,
        database_name character varying(128) NOT NULL,
        host_summary character varying(200) NOT NULL,
        encrypted_connection_string text NOT NULL,
        encrypted_migrations_connection_string text,
        isolation_mode character varying(24) NOT NULL,
        provisioning_mode character varying(32) NOT NULL,
        status character varying(24) NOT NULL,
        schema_version character varying(64),
        last_verified_at_utc timestamptz,
        last_error_code character varying(64),
        created_at_utc timestamptz NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_tenant_database_routes PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261228162827_AddTenantDatabaseRoutes') THEN
    CREATE INDEX ix_tenant_database_routes_status ON tenant_database_routes (status);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261228162827_AddTenantDatabaseRoutes') THEN
    CREATE UNIQUE INDEX ix_tenant_database_routes_tenant_id_workload ON tenant_database_routes (tenant_id, workload);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_foundation WHERE "migration_id" = '20261228162827_AddTenantDatabaseRoutes') THEN
    ALTER TABLE public.tenant_database_routes ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.tenant_database_routes FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS tenant_database_routes_isolation ON public.tenant_database_routes;
    CREATE POLICY tenant_database_routes_isolation ON public.tenant_database_routes
        USING (
            tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid
            OR current_setting('app.platform_scope', true) = 'true'
        )
        WITH CHECK (
            tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid
            OR current_setting('app.platform_scope', true) = 'true'
        );
    INSERT INTO public.__ef_migrations_foundation (migration_id, product_version)
    VALUES ('20261228162827_AddTenantDatabaseRoutes', '10.0.16');
    END IF;
END $EF$;
COMMIT;
