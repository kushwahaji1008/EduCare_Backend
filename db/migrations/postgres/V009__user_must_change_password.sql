START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228152151_AddUserMustChangePassword') THEN
    ALTER TABLE users ADD must_change_password boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228152151_AddUserMustChangePassword') THEN
    INSERT INTO public.__ef_migrations_identity (migration_id, product_version)
    VALUES ('20261228152151_AddUserMustChangePassword', '10.0.16');
    END IF;
END $EF$;
COMMIT;

