-- Rollback V012: remove platform_role_code column from users
ALTER TABLE public.users DROP COLUMN IF EXISTS platform_role_code;
DELETE FROM public.__ef_migrations_identity WHERE migration_id LIKE '%AddPlatformStaffRoles';
