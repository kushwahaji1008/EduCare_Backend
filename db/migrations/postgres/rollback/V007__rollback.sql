-- Rollback V007: drop registration_email_otps table
DROP TABLE IF EXISTS public.registration_email_otps;
DELETE FROM public.__ef_migrations_identity WHERE migration_id LIKE '%AddRegistrationEmailOtp';
