START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228110658_AddRegistrationEmailOtp') THEN
    CREATE TABLE registration_email_otps (
        id uuid NOT NULL,
        normalized_email character varying(256) NOT NULL,
        otp_salt character varying(64) NOT NULL,
        otp_hash character varying(128) NOT NULL,
        attempt_count integer NOT NULL,
        max_attempts integer NOT NULL,
        expires_at_utc timestamptz NOT NULL,
        consumed_at_utc timestamptz,
        revoked_at_utc timestamptz,
        ip_address_hash character varying(128),
        created_at_utc timestamptz NOT NULL,
        CONSTRAINT pk_registration_email_otps PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228110658_AddRegistrationEmailOtp') THEN
    CREATE INDEX ix_registration_email_otps_normalized_email_created_at_utc ON registration_email_otps (normalized_email, created_at_utc);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM public.__ef_migrations_identity WHERE "migration_id" = '20261228110658_AddRegistrationEmailOtp') THEN
    INSERT INTO public.__ef_migrations_identity (migration_id, product_version)
    VALUES ('20261228110658_AddRegistrationEmailOtp', '10.0.16');
    END IF;
END $EF$;
COMMIT;

