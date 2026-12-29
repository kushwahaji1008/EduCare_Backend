START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228181025_AddPlatformStaffRoles') THEN
    ALTER TABLE users ADD platform_role_code character varying(64);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228181025_AddPlatformStaffRoles') THEN
    INSERT INTO public.__ef_migrations_identity (migration_id, product_version)
    VALUES ('20261228181025_AddPlatformStaffRoles', '10.0.16');
    END IF;
END $EF$;
COMMIT;

