-- Rollback V019
START TRANSACTION;

ALTER TABLE public.institution_holidays
    DROP COLUMN IF EXISTS category;

ALTER TABLE public.tenant_domains
    DROP COLUMN IF EXISTS verification_error,
    DROP COLUMN IF EXISTS last_checked_at_utc;

ALTER TABLE public.tenant_settings
    DROP COLUMN IF EXISTS late_fee_grace_days,
    DROP COLUMN IF EXISTS attendance_threshold_percent,
    DROP COLUMN IF EXISTS logo_object_key,
    DROP COLUMN IF EXISTS primary_color_hex,
    DROP COLUMN IF EXISTS gst_number;

DELETE FROM public.__ef_migrations_platform
WHERE migration_id = '20261230190613_PlatformServiceEnhancements';

COMMIT;
