-- V021: StorageService private file vault tables (stored_files, tenant_storage_usage) with ENABLE + FORCE RLS.
START TRANSACTION;

CREATE TABLE IF NOT EXISTS public.stored_files (
    id uuid NOT NULL,
    tenant_id uuid NOT NULL,
    branch_id uuid,
    owner_module character varying(60) NOT NULL,
    owner_entity_type character varying(60) NOT NULL,
    owner_entity_id uuid,
    original_file_name character varying(255) NOT NULL,
    storage_key character varying(500) NOT NULL,
    content_type character varying(120) NOT NULL,
    size_bytes bigint NOT NULL,
    sha256checksum char(64) NOT NULL,
    scan_status character varying(30) NOT NULL DEFAULT 'pending_scan',
    scan_engine character varying(60),
    scan_details text,
    scanned_at_utc timestamptz,
    scan_retry_count integer NOT NULL DEFAULT 0,
    next_scan_attempt_at_utc timestamptz,
    uploaded_by uuid NOT NULL,
    retention_until_utc timestamptz,
    is_deleted boolean NOT NULL DEFAULT false,
    deleted_at_utc timestamptz,
    deleted_by uuid,
    created_at_utc timestamptz NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_stored_files PRIMARY KEY (id),
    CONSTRAINT ck_stored_files_size_positive CHECK (size_bytes > 0)
);

CREATE UNIQUE INDEX IF NOT EXISTS ix_stored_files_storage_key ON public.stored_files (storage_key);
CREATE INDEX IF NOT EXISTS ix_stored_files_tenant_id ON public.stored_files (tenant_id);
CREATE INDEX IF NOT EXISTS ix_stored_files_branch_id ON public.stored_files (branch_id);
CREATE INDEX IF NOT EXISTS ix_stored_files_scan_status ON public.stored_files (scan_status);
CREATE INDEX IF NOT EXISTS ix_stored_files_owner_module ON public.stored_files (owner_module);
CREATE INDEX IF NOT EXISTS ix_stored_files_owner_entity_type_owner_entity_id ON public.stored_files (owner_entity_type, owner_entity_id);
CREATE INDEX IF NOT EXISTS ix_stored_files_created_at_utc ON public.stored_files (created_at_utc);
CREATE INDEX IF NOT EXISTS ix_stored_files_tenant_id_scan_status_is_deleted ON public.stored_files (tenant_id, scan_status, is_deleted);

CREATE TABLE IF NOT EXISTS public.tenant_storage_usage (
    tenant_id uuid NOT NULL,
    used_bytes bigint NOT NULL DEFAULT 0,
    file_count integer NOT NULL DEFAULT 0,
    updated_at_utc timestamptz NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_tenant_storage_usage PRIMARY KEY (tenant_id),
    CONSTRAINT ck_tenant_storage_usage_non_negative CHECK (used_bytes >= 0),
    CONSTRAINT ck_tenant_storage_usage_file_count_non_negative CHECK (file_count >= 0)
);

ALTER TABLE public.stored_files ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.stored_files FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_policy ON public.stored_files;
CREATE POLICY tenant_isolation_policy ON public.stored_files
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

ALTER TABLE public.tenant_storage_usage ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.tenant_storage_usage FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation_policy ON public.tenant_storage_usage;
CREATE POLICY tenant_isolation_policy ON public.tenant_storage_usage
    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
        GRANT SELECT, INSERT, UPDATE, DELETE ON public.stored_files TO educare_app;
        GRANT SELECT, INSERT, UPDATE, DELETE ON public.tenant_storage_usage TO educare_app;
    END IF;
END $$;

DO $$ BEGIN
    IF to_regclass('public.__ef_migrations_storage') IS NOT NULL THEN
        INSERT INTO public.__ef_migrations_storage (migration_id, product_version)
        VALUES ('20261230193611_InitialStorageVault', '10.0.16')
        ON CONFLICT (migration_id) DO NOTHING;
    END IF;
END $$;

COMMIT;
