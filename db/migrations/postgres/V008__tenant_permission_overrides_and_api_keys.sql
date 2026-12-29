START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228140604_AddTenantPermissionOverridesAndApiKeys') THEN
    CREATE TABLE tenant_api_keys (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        name character varying(120) NOT NULL,
        key_prefix character varying(24) NOT NULL,
        key_hash character varying(128) NOT NULL,
        scopes_csv character varying(1000) NOT NULL,
        expires_at_utc timestamptz,
        revoked_at_utc timestamptz,
        created_by_user_id uuid NOT NULL,
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_tenant_api_keys PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228140604_AddTenantPermissionOverridesAndApiKeys') THEN
    CREATE TABLE tenant_role_permission_overrides (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        role_id uuid NOT NULL,
        permission_id uuid NOT NULL,
        effect character varying(16) NOT NULL,
        updated_by_user_id uuid NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_tenant_role_permission_overrides PRIMARY KEY (id),
        CONSTRAINT fk_tenant_role_permission_overrides_permissions_permission_id FOREIGN KEY (permission_id) REFERENCES permissions (id) ON DELETE CASCADE,
        CONSTRAINT fk_tenant_role_permission_overrides_roles_role_id FOREIGN KEY (role_id) REFERENCES roles (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228140604_AddTenantPermissionOverridesAndApiKeys') THEN
    CREATE TABLE user_permission_overrides (
        id uuid NOT NULL,
        tenant_id uuid NOT NULL,
        membership_id uuid NOT NULL,
        permission_id uuid NOT NULL,
        effect character varying(16) NOT NULL,
        updated_by_user_id uuid NOT NULL,
        updated_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_user_permission_overrides PRIMARY KEY (id),
        CONSTRAINT fk_user_permission_overrides_permissions_permission_id FOREIGN KEY (permission_id) REFERENCES permissions (id) ON DELETE CASCADE,
        CONSTRAINT fk_user_permission_overrides_user_tenant_memberships_tenant_id FOREIGN KEY (tenant_id, membership_id) REFERENCES user_tenant_memberships (tenant_id, id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228140604_AddTenantPermissionOverridesAndApiKeys') THEN
    CREATE UNIQUE INDEX ix_tenant_api_keys_key_hash ON tenant_api_keys (key_hash);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228140604_AddTenantPermissionOverridesAndApiKeys') THEN
    CREATE INDEX ix_tenant_api_keys_tenant_id_revoked_at_utc ON tenant_api_keys (tenant_id, revoked_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228140604_AddTenantPermissionOverridesAndApiKeys') THEN
    CREATE INDEX ix_tenant_role_permission_overrides_permission_id ON tenant_role_permission_overrides (permission_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228140604_AddTenantPermissionOverridesAndApiKeys') THEN
    CREATE INDEX ix_tenant_role_permission_overrides_role_id ON tenant_role_permission_overrides (role_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228140604_AddTenantPermissionOverridesAndApiKeys') THEN
    CREATE UNIQUE INDEX ix_tenant_role_permission_overrides_tenant_id_role_id_permissi ON tenant_role_permission_overrides (tenant_id, role_id, permission_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228140604_AddTenantPermissionOverridesAndApiKeys') THEN
    CREATE INDEX ix_user_permission_overrides_permission_id ON user_permission_overrides (permission_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228140604_AddTenantPermissionOverridesAndApiKeys') THEN
    CREATE UNIQUE INDEX ix_user_permission_overrides_tenant_id_membership_id_permissio ON user_permission_overrides (tenant_id, membership_id, permission_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228140604_AddTenantPermissionOverridesAndApiKeys') THEN
    ALTER TABLE public.tenant_api_keys ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.tenant_api_keys FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS tenant_api_keys_tenant_isolation ON public.tenant_api_keys;
    CREATE POLICY tenant_api_keys_tenant_isolation ON public.tenant_api_keys
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY tenant_api_keys_tenant_isolation_permissive ON public.tenant_api_keys
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228140604_AddTenantPermissionOverridesAndApiKeys') THEN
    ALTER TABLE public.tenant_role_permission_overrides ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.tenant_role_permission_overrides FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS tenant_role_permission_overrides_tenant_isolation ON public.tenant_role_permission_overrides;
    CREATE POLICY tenant_role_permission_overrides_tenant_isolation ON public.tenant_role_permission_overrides
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY tenant_role_permission_overrides_tenant_isolation_permissive ON public.tenant_role_permission_overrides
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228140604_AddTenantPermissionOverridesAndApiKeys') THEN
    ALTER TABLE public.user_permission_overrides ENABLE ROW LEVEL SECURITY;
    ALTER TABLE public.user_permission_overrides FORCE ROW LEVEL SECURITY;
    DROP POLICY IF EXISTS user_permission_overrides_tenant_isolation ON public.user_permission_overrides;
    CREATE POLICY user_permission_overrides_tenant_isolation ON public.user_permission_overrides
        AS RESTRICTIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    CREATE POLICY user_permission_overrides_tenant_isolation_permissive ON public.user_permission_overrides
        AS PERMISSIVE
        FOR ALL
        USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
        WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228140604_AddTenantPermissionOverridesAndApiKeys') THEN
    INSERT INTO public.__ef_migrations_identity (migration_id, product_version)
    VALUES ('20261228140604_AddTenantPermissionOverridesAndApiKeys', '10.0.16');
    END IF;
END $EF$;
COMMIT;

