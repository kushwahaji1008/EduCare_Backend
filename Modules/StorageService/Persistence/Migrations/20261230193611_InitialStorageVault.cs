using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Storage.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialStorageVault : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "stored_files",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    owner_module = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    owner_entity_type = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    owner_entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    original_file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    storage_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    content_type = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    sha256checksum = table.Column<string>(type: "char(64)", maxLength: 64, nullable: false),
                    scan_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "pending_scan"),
                    scan_engine = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    scan_details = table.Column<string>(type: "text", nullable: true),
                    scanned_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    scan_retry_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    next_scan_attempt_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    uploaded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    retention_until_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    deleted_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stored_files", x => x.id);
                    table.CheckConstraint("ck_stored_files_size_positive", "size_bytes > 0");
                });

            migrationBuilder.CreateTable(
                name: "tenant_storage_usage",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    used_bytes = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    file_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tenant_storage_usage", x => x.tenant_id);
                    table.CheckConstraint("ck_tenant_storage_usage_file_count_non_negative", "file_count >= 0");
                    table.CheckConstraint("ck_tenant_storage_usage_non_negative", "used_bytes >= 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_stored_files_branch_id",
                table: "stored_files",
                column: "branch_id");

            migrationBuilder.CreateIndex(
                name: "ix_stored_files_created_at_utc",
                table: "stored_files",
                column: "created_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_stored_files_owner_entity_type_owner_entity_id",
                table: "stored_files",
                columns: new[] { "owner_entity_type", "owner_entity_id" });

            migrationBuilder.CreateIndex(
                name: "ix_stored_files_owner_module",
                table: "stored_files",
                column: "owner_module");

            migrationBuilder.CreateIndex(
                name: "ix_stored_files_scan_status",
                table: "stored_files",
                column: "scan_status");

            migrationBuilder.CreateIndex(
                name: "ix_stored_files_storage_key",
                table: "stored_files",
                column: "storage_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stored_files_tenant_id",
                table: "stored_files",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_stored_files_tenant_id_scan_status_is_deleted",
                table: "stored_files",
                columns: new[] { "tenant_id", "scan_status", "is_deleted" });

            migrationBuilder.Sql("""
                ALTER TABLE public.stored_files ENABLE ROW LEVEL SECURITY;
                ALTER TABLE public.stored_files FORCE ROW LEVEL SECURITY;
                DROP POLICY IF EXISTS tenant_isolation_policy ON public.stored_files;
                CREATE POLICY tenant_isolation_policy ON public.stored_files
                    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
                    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

                ALTER TABLE public.tenant_storage_usage ENABLE ROW LEVEL SECURITY;
                ALTER TABLE public.tenant_storage_usage FORCE ROW LEVEL SECURITY;
                DROP POLICY IF EXISTS tenant_isolation_policy ON public.tenant_storage_usage;
                CREATE POLICY tenant_isolation_policy ON public.tenant_storage_usage
                    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
                    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON public.stored_files TO educare_app;
                        GRANT SELECT, INSERT, UPDATE, DELETE ON public.tenant_storage_usage TO educare_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "stored_files");

            migrationBuilder.DropTable(
                name: "tenant_storage_usage");
        }
    }
}
