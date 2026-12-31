-- Rollback V020
START TRANSACTION;

ALTER TABLE public.tenant_api_keys
    DROP COLUMN IF EXISTS last_used_at_utc;

ALTER TABLE public.security_policies
    DROP COLUMN IF EXISTS ip_allowlist_cidrs,
    DROP COLUMN IF EXISTS min_password_length;

DELETE FROM public.__ef_migrations_identity
WHERE migration_id = '20261230192715_IdentityServiceEnhancements';

COMMIT;
