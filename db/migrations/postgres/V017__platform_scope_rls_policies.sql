-- V017: Allow explicit app.platform_scope='true' on SaaS control-plane subscription/invoice tables
-- while keeping ENABLE + FORCE ROW LEVEL SECURITY strictly enforced (fail-closed when unset).
START TRANSACTION;

DO $$
DECLARE
    v_tbl text;
BEGIN
    FOREACH v_tbl IN ARRAY ARRAY['tenant_subscriptions', 'subscription_invoices']
    LOOP
        EXECUTE format('ALTER TABLE public.%I ENABLE ROW LEVEL SECURITY;', v_tbl);
        EXECUTE format('ALTER TABLE public.%I FORCE ROW LEVEL SECURITY;', v_tbl);
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I;', v_tbl || '_tenant_isolation', v_tbl);
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I;', v_tbl || '_tenant_isolation_permissive', v_tbl);
        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I;', v_tbl || '_control_plane_isolation', v_tbl);
        EXECUTE format(
            'CREATE POLICY %I ON public.%I USING (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid OR current_setting(''app.platform_scope'', true) = ''true'') WITH CHECK (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid OR current_setting(''app.platform_scope'', true) = ''true'');',
            v_tbl || '_control_plane_isolation', v_tbl);
    END LOOP;
END
$$;

INSERT INTO public.__ef_migrations_platform (migration_id, product_version)
VALUES ('20261228215313_AddPlatformScopeControlPlaneRls', '10.0.16')
ON CONFLICT DO NOTHING;

COMMIT;
