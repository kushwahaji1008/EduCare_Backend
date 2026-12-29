using EduCore.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCore.Modules.Identity.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantPermissionOverridesAndApiKeys : Migration
    {
        private static readonly string[] PrincipalCols = ["tenant_id", "id"];
        private static readonly string[] ApiKeyTenantRevokedCols = ["tenant_id", "revoked_at_utc"];
        private static readonly string[] RoleOvUniqueCols = ["tenant_id", "role_id", "permission_id"];
        private static readonly string[] UserOvUniqueCols = ["tenant_id", "membership_id", "permission_id"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tenant_api_keys",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    key_prefix = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    key_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    scopes_csv = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    expires_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    revoked_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tenant_api_keys", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tenant_role_permission_overrides",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permission_id = table.Column<Guid>(type: "uuid", nullable: false),
                    effect = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tenant_role_permission_overrides", x => x.id);
                    table.ForeignKey(
                        name: "fk_tenant_role_permission_overrides_permissions_permission_id",
                        column: x => x.permission_id,
                        principalTable: "permissions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_tenant_role_permission_overrides_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_permission_overrides",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permission_id = table.Column<Guid>(type: "uuid", nullable: false),
                    effect = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_permission_overrides", x => x.id);
                    table.ForeignKey(
                        name: "fk_user_permission_overrides_permissions_permission_id",
                        column: x => x.permission_id,
                        principalTable: "permissions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_user_permission_overrides_user_tenant_memberships_tenant_id",
                        columns: x => new { x.tenant_id, x.membership_id },
                        principalTable: "user_tenant_memberships",
                        principalColumns: PrincipalCols,
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tenant_api_keys_key_hash",
                table: "tenant_api_keys",
                column: "key_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tenant_api_keys_tenant_id_revoked_at_utc",
                table: "tenant_api_keys",
                columns: ApiKeyTenantRevokedCols);

            migrationBuilder.CreateIndex(
                name: "ix_tenant_role_permission_overrides_permission_id",
                table: "tenant_role_permission_overrides",
                column: "permission_id");

            migrationBuilder.CreateIndex(
                name: "ix_tenant_role_permission_overrides_role_id",
                table: "tenant_role_permission_overrides",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "ix_tenant_role_permission_overrides_tenant_id_role_id_permissi",
                table: "tenant_role_permission_overrides",
                columns: RoleOvUniqueCols,
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_permission_overrides_permission_id",
                table: "user_permission_overrides",
                column: "permission_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_permission_overrides_tenant_id_membership_id_permissio",
                table: "user_permission_overrides",
                columns: UserOvUniqueCols,
                unique: true);

            // Enforce ENABLE + FORCE ROW LEVEL SECURITY on all 3 new tenant-owned tables (SEC-TEN-002)
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("tenant_api_keys"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("tenant_role_permission_overrides"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("user_permission_overrides"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("user_permission_overrides"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("tenant_role_permission_overrides"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("tenant_api_keys"));

            migrationBuilder.DropTable(name: "tenant_api_keys");
            migrationBuilder.DropTable(name: "tenant_role_permission_overrides");
            migrationBuilder.DropTable(name: "user_permission_overrides");
        }
    }
}
