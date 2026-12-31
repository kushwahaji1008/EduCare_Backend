-- Rollback V021
START TRANSACTION;

DROP TABLE IF EXISTS public.stored_files;
DROP TABLE IF EXISTS public.tenant_storage_usage;

DELETE FROM public.__ef_migrations_storage
WHERE migration_id = '20261230193611_InitialStorageVault';

COMMIT;
