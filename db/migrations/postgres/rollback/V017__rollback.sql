-- Rollback V017: restore strict tenant-only RLS policies on tenant_subscriptions and subscription_invoices.
START TRANSACTION;

DO $$
DECLARE
    v_tbl text;
BEGIN
    FOREACH v_tbl IN ARRAY ARRAY['tenant_subscriptions', 'subscription_invoices']
    LOOP
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I;', v_tbl || '_control_plane_isolation', v_tbl);
        EXECUTE format(
            'CREATE POLICY %I ON public.%I AS RESTRICTIVE FOR ALL USING (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid);',
            v_tbl || '_tenant_isolation', v_tbl);
        EXECUTE format(
            'CREATE POLICY %I ON public.%I AS PERMISSIVE FOR ALL USING (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid);',
            v_tbl || '_tenant_isolation_permissive', v_tbl);
    END LOOP;
END
$$;

DELETE FROM public.__ef_migrations_platform WHERE migration_id = '20261228215313_AddPlatformScopeControlPlaneRls';

COMMIT;
