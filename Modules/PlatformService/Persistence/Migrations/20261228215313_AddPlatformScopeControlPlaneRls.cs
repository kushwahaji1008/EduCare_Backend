using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCare.Modules.Platform.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlatformScopeControlPlaneRls : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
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
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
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
                """);
        }
    }
}
