-- Rollback V009: remove must_change_password column from users
ALTER TABLE public.users DROP COLUMN IF EXISTS must_change_password;
DELETE FROM public.__ef_migrations_identity WHERE migration_id LIKE '%AddUserMustChangePassword';
