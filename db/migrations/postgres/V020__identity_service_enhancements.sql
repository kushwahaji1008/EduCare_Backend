-- V020: IdentityService security policy CIDR allowlist, minimum password length, and API key last-used tracking.
START TRANSACTION;

ALTER TABLE public.security_policies
    ADD COLUMN IF NOT EXISTS min_password_length integer NOT NULL DEFAULT 8,
    ADD COLUMN IF NOT EXISTS ip_allowlist_cidrs character varying(2000);

ALTER TABLE public.tenant_api_keys
    ADD COLUMN IF NOT EXISTS last_used_at_utc timestamptz;

DO $$ BEGIN
    IF to_regclass('public.__ef_migrations_identity') IS NOT NULL THEN
        INSERT INTO public.__ef_migrations_identity (migration_id, product_version)
        VALUES ('20261230192715_IdentityServiceEnhancements', '10.0.16')
        ON CONFLICT (migration_id) DO NOTHING;
    END IF;
END $$;

COMMIT;
