-- Rollback V032: AnalyticsService Enhancements

BEGIN;

DO $$
DECLARE
    tbl text;
BEGIN
    FOREACH tbl IN ARRAY ARRAY['tenant_ai_quotas', 'saved_reports', 'automation_rules', 'automation_execution_logs', 'ai_usage_logs']
    LOOP
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I', tbl || '_tenant_isolation_permissive', tbl);
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I', tbl || '_tenant_isolation', tbl);
        EXECUTE format('ALTER TABLE public.%I DISABLE ROW LEVEL SECURITY', tbl);
    END LOOP;
END $$;

DROP TABLE IF EXISTS public.tenant_ai_quotas;
DROP TABLE IF EXISTS public.saved_reports;
DROP TABLE IF EXISTS public.automation_rules;
DROP TABLE IF EXISTS public.automation_execution_logs;
DROP TABLE IF EXISTS public.ai_usage_logs;

ALTER TABLE public.ai_content_drafts DROP COLUMN IF EXISTS requires_human_review;
ALTER TABLE public.report_export_jobs DROP COLUMN IF EXISTS output_file_id, DROP COLUMN IF EXISTS format, DROP COLUMN IF EXISTS error_message;

COMMIT;
