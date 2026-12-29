-- =============================================================================
-- EduCore RLS Verification Smoke Check (Run as superuser or educore_owner)
-- Confirms:
--   1. educore_app cannot bypass RLS and is not superuser.
--   2. Every tenant-owned table has relrowsecurity=true AND relforcerowsecurity=true.
--   3. audit_logs denies UPDATE/DELETE privileges to educore_app.
--   4. Missing app.tenant_id returns 0 rows (fail closed) under educore_app.
-- =============================================================================

DO $$
DECLARE
    v_super boolean;
    v_bypass boolean;
    v_rls_count integer;
    v_tbl text;
    v_has_rls boolean;
    v_force_rls boolean;
BEGIN
    SELECT rolsuper, rolbypassrls
      INTO v_super, v_bypass
      FROM pg_roles
     WHERE rolname = 'educore_app';

    IF v_super IS TRUE OR v_bypass IS TRUE THEN
        RAISE EXCEPTION 'SECURITY FAILURE: educore_app must have NOSUPERUSER and NOBYPASSRLS.';
    END IF;

    -- Verify every table containing a tenant_id column enforces ENABLE + FORCE RLS
    FOR v_tbl IN
        SELECT c.table_name
          FROM information_schema.columns c
          JOIN information_schema.tables t
            ON t.table_schema = c.table_schema
           AND t.table_name = c.table_name
         WHERE c.table_schema = 'public'
           AND t.table_type = 'BASE TABLE'
           AND c.column_name = 'tenant_id'
    LOOP
        SELECT pc.relrowsecurity, pc.relforcerowsecurity
          INTO v_has_rls, v_force_rls
          FROM pg_class pc
          JOIN pg_namespace pn ON pn.oid = pc.relnamespace
         WHERE pn.nspname = 'public'
           AND pc.relname = v_tbl;

        IF NOT COALESCE(v_has_rls, false) OR NOT COALESCE(v_force_rls, false) THEN
            RAISE EXCEPTION 'RLS FAILURE: table %.% has tenant_id column but ENABLE/FORCE RLS is missing (rls=%, force=%).',
                'public', v_tbl, v_has_rls, v_force_rls;
        END IF;
    END LOOP;

    -- Verify append-only immutability grants for educore_app (SEC-AUD-001, SEC-FIN-001, FR-AI-001)
    FOREACH v_tbl IN ARRAY ARRAY[
        'audit_logs',
        'journal_entries',
        'journal_entry_lines',
        'fee_ledger_entries',
        'payment_allocations',
        'subscription_invoice_transactions',
        'platform_partner_commissions',
        'ai_tool_invocation_logs'
    ]
    LOOP
        IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'public' AND table_name = v_tbl) THEN
            IF has_table_privilege('educore_app', format('public.%I', v_tbl), 'UPDATE')
               OR has_table_privilege('educore_app', format('public.%I', v_tbl), 'DELETE')
               OR has_table_privilege('educore_app', format('public.%I', v_tbl), 'TRUNCATE') THEN
                RAISE EXCEPTION 'IMMUTABILITY FAILURE: educore_app must NOT have UPDATE/DELETE/TRUNCATE on public.%.', v_tbl;
            END IF;
        END IF;
    END LOOP;

    -- Verify fail-closed read on tenant_isolation_probes (if exists)
    IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'audit_logs') THEN
        EXECUTE 'SET LOCAL ROLE educore_app';
        PERFORM set_config('app.tenant_id', '', true);
        EXECUTE 'SELECT count(*) FROM public.audit_logs' INTO v_rls_count;
        EXECUTE 'RESET ROLE';
        IF v_rls_count <> 0 THEN
            RAISE EXCEPTION 'FAIL-CLOSED FAILURE: expected 0 rows with empty app.tenant_id, got %.', v_rls_count;
        END IF;
    END IF;

    RAISE NOTICE 'EduCore RLS verification PASSED.';
END
$$;
