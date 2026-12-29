-- Rollback V008: drop tenant override & API key tables
DROP TABLE IF EXISTS public.user_permission_overrides;
DROP TABLE IF EXISTS public.tenant_role_permission_overrides;
DROP TABLE IF EXISTS public.tenant_api_keys;
DELETE FROM public.__ef_migrations_identity WHERE migration_id LIKE '%AddTenantPermissionOverridesAndApiKeys';
