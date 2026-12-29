using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCore.BuildingBlocks.Persistence.Foundation.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantDatabaseRoutes : Migration
    {
        private static readonly string[] TenantWorkloadCols = ["tenant_id", "workload"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tenant_database_routes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    workload = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    database_name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    host_summary = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    encrypted_connection_string = table.Column<string>(type: "text", nullable: false),
                    encrypted_migrations_connection_string = table.Column<string>(type: "text", nullable: true),
                    isolation_mode = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    provisioning_mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    schema_version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    last_verified_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    last_error_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tenant_database_routes", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tenant_database_routes_status",
                table: "tenant_database_routes",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_tenant_database_routes_tenant_id_workload",
                table: "tenant_database_routes",
                columns: TenantWorkloadCols,
                unique: true);

            migrationBuilder.Sql("""
                ALTER TABLE public.tenant_database_routes ENABLE ROW LEVEL SECURITY;
                ALTER TABLE public.tenant_database_routes FORCE ROW LEVEL SECURITY;
                DROP POLICY IF EXISTS tenant_database_routes_isolation ON public.tenant_database_routes;
                CREATE POLICY tenant_database_routes_isolation ON public.tenant_database_routes
                    USING (
                        tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid
                        OR current_setting('app.platform_scope', true) = 'true'
                    )
                    WITH CHECK (
                        tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid
                        OR current_setting('app.platform_scope', true) = 'true'
                    );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP POLICY IF EXISTS tenant_database_routes_isolation ON public.tenant_database_routes;
                ALTER TABLE IF EXISTS public.tenant_database_routes NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE IF EXISTS public.tenant_database_routes DISABLE ROW LEVEL SECURITY;
                """);
            migrationBuilder.DropTable(
                name: "tenant_database_routes");
        }
    }
}
