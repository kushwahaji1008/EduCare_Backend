-- Rollback V011: drop global tenant_database_routes catalog table
DROP TABLE IF EXISTS public.tenant_database_routes;
DELETE FROM public.__ef_migrations_foundation WHERE migration_id LIKE '%AddTenantDatabaseRoutes';
