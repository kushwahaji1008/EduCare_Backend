using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Platform.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFeatureCatalogAndOverrides : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "annual_price",
                table: "subscription_plans",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "monthly_price",
                table: "subscription_plans",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<long>(
                name: "limit_value",
                table: "plan_features",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "feature_catalog",
                columns: table => new
                {
                    key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    module_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    display_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    category = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    is_metered = table.Column<bool>(type: "boolean", nullable: false),
                    meter_unit = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_feature_catalog", x => x.key);
                });

            migrationBuilder.CreateTable(
                name: "tenant_feature_overrides",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    feature_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    limit_value = table.Column<long>(type: "bigint", nullable: true),
                    source = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    expires_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tenant_feature_overrides", x => new { x.tenant_id, x.feature_key });
                    table.ForeignKey(
                        name: "fk_tenant_feature_overrides_feature_catalog_feature_key",
                        column: x => x.feature_key,
                        principalTable: "feature_catalog",
                        principalColumn: "key",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tenant_feature_overrides_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tenant_feature_overrides_feature_key",
                table: "tenant_feature_overrides",
                column: "feature_key");

            migrationBuilder.CreateIndex(
                name: "ix_tenant_feature_overrides_tenant_id_expires_at_utc",
                table: "tenant_feature_overrides",
                columns: new[] { "tenant_id", "expires_at_utc" });

            migrationBuilder.Sql("""
                UPDATE public.subscription_plans
                   SET monthly_price = price_amount,
                       annual_price = CASE WHEN annual_price = 0 THEN price_amount * 10 ELSE annual_price END
                 WHERE monthly_price = 0 AND price_amount > 0;

                ALTER TABLE public.tenant_feature_overrides ENABLE ROW LEVEL SECURITY;
                ALTER TABLE public.tenant_feature_overrides FORCE ROW LEVEL SECURITY;
                DROP POLICY IF EXISTS tenant_feature_overrides_isolation ON public.tenant_feature_overrides;
                CREATE POLICY tenant_feature_overrides_isolation ON public.tenant_feature_overrides
                    USING (
                        tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid
                        OR current_setting('app.platform_scope', true) = 'true'
                    )
                    WITH CHECK (
                        tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid
                        OR current_setting('app.platform_scope', true) = 'true'
                    );

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
                        GRANT SELECT ON TABLE public.feature_catalog TO educare_app;
                        GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE public.tenant_feature_overrides TO educare_app;
                    END IF;
                END
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tenant_feature_overrides");

            migrationBuilder.DropTable(
                name: "feature_catalog");

            migrationBuilder.DropColumn(
                name: "annual_price",
                table: "subscription_plans");

            migrationBuilder.DropColumn(
                name: "monthly_price",
                table: "subscription_plans");

            migrationBuilder.DropColumn(
                name: "limit_value",
                table: "plan_features");
        }
    }
}
