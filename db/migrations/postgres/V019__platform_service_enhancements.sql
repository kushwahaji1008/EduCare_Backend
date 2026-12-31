-- V019: PlatformService branding, policy thresholds, holiday category, and DNS check metadata.
START TRANSACTION;

ALTER TABLE public.tenant_settings
    ADD COLUMN IF NOT EXISTS gst_number character varying(32),
    ADD COLUMN IF NOT EXISTS primary_color_hex character varying(16) NOT NULL DEFAULT '#0f172a',
    ADD COLUMN IF NOT EXISTS logo_object_key character varying(512),
    ADD COLUMN IF NOT EXISTS attendance_threshold_percent integer NOT NULL DEFAULT 75,
    ADD COLUMN IF NOT EXISTS late_fee_grace_days integer NOT NULL DEFAULT 5;

ALTER TABLE public.tenant_domains
    ADD COLUMN IF NOT EXISTS last_checked_at_utc timestamptz,
    ADD COLUMN IF NOT EXISTS verification_error character varying(300);

ALTER TABLE public.institution_holidays
    ADD COLUMN IF NOT EXISTS category character varying(32) NOT NULL DEFAULT 'Public';

INSERT INTO public.__ef_migrations_platform (migration_id, product_version)
VALUES ('20261230190613_PlatformServiceEnhancements', '10.0.16')
ON CONFLICT (migration_id) DO NOTHING;

COMMIT;
