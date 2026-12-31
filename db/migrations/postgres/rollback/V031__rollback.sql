-- Rollback V031: NotificationService Enhancements

BEGIN;

DO $$
DECLARE
    tbl text;
BEGIN
    FOREACH tbl IN ARRAY ARRAY[
        'user_notification_preferences',
        'tenant_message_usage',
        'notification_template_versions',
        'notification_provider_webhook_logs',
        'notification_idempotency_records',
        'notification_dispatch_jobs',
        'notification_dead_letters',
        'notification_credit_transactions',
        'announcements'
    ]
    LOOP
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I', tbl || '_tenant_isolation_permissive', tbl);
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I', tbl || '_tenant_isolation', tbl);
        EXECUTE format('ALTER TABLE public.%I DISABLE ROW LEVEL SECURITY', tbl);
    END LOOP;
END $$;

DROP TABLE IF EXISTS public.user_notification_preferences;
DROP TABLE IF EXISTS public.tenant_message_usage;
DROP TABLE IF EXISTS public.notification_template_versions;
DROP TABLE IF EXISTS public.notification_provider_webhook_logs;
DROP TABLE IF EXISTS public.notification_idempotency_records;
DROP TABLE IF EXISTS public.notification_dispatch_jobs;
DROP TABLE IF EXISTS public.notification_dead_letters;
DROP TABLE IF EXISTS public.notification_credit_transactions;
DROP TABLE IF EXISTS public.announcements;

DROP INDEX IF EXISTS public.ix_notification_deliveries_tenant_id_provider_reference;
DROP INDEX IF EXISTS public.ix_notification_templates_tenant_id_event_key_channel_locale;

ALTER TABLE public.in_app_notifications DROP COLUMN IF EXISTS updated_at_utc, DROP COLUMN IF EXISTS priority, DROP COLUMN IF EXISTS created_by_user_id, DROP COLUMN IF EXISTS action_url;
ALTER TABLE public.notification_deliveries DROP COLUMN IF EXISTS updated_at_utc, DROP COLUMN IF EXISTS notification_id, DROP COLUMN IF EXISTS destination_masked, DROP COLUMN IF EXISTS delivered_at_utc, DROP COLUMN IF EXISTS attempt_count, DROP COLUMN IF EXISTS announcement_id;
ALTER TABLE public.notification_templates DROP COLUMN IF EXISTS version, DROP COLUMN IF EXISTS updated_at_utc, DROP COLUMN IF EXISTS provider_template_id, DROP COLUMN IF EXISTS event_key, DROP COLUMN IF EXISTS created_by_user_id, DROP COLUMN IF EXISTS created_at_utc;

COMMIT;
