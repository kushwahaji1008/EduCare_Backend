-- Rollback V010: drop persisted ASP.NET Core DataProtection keys table
DROP TABLE IF EXISTS public.data_protection_keys;
DELETE FROM public.__ef_migrations_foundation WHERE migration_id LIKE '%AddDataProtectionKeys';
