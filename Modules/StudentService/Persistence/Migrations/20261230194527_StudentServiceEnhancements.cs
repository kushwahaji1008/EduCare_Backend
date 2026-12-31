using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Students.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StudentServiceEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "photo_object_key",
                table: "students",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "roll_number",
                table: "students",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "student_notes",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "student_import_errors",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    import_job_id = table.Column<Guid>(type: "uuid", nullable: false),
                    row_number = table.Column<int>(type: "integer", nullable: false),
                    column_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    error_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    error_message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_import_errors", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "student_import_jobs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    total_rows = table.Column<int>(type: "integer", nullable: false),
                    valid_rows = table.Column<int>(type: "integer", nullable: false),
                    invalid_rows = table.Column<int>(type: "integer", nullable: false),
                    imported_rows = table.Column<int>(type: "integer", nullable: false),
                    failed_rows = table.Column<int>(type: "integer", nullable: false),
                    staged_rows_json = table.Column<string>(type: "jsonb", nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_import_jobs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "student_lifecycle_history",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    previous_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    new_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    effective_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    performed_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    correlation_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_lifecycle_history", x => x.id);
                    table.ForeignKey(
                        name: "fk_student_lifecycle_history_students_tenant_id_student_id",
                        columns: x => new { x.tenant_id, x.student_id },
                        principalTable: "students",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_students_tenant_id_linked_user_id",
                table: "students",
                columns: new[] { "tenant_id", "linked_user_id" });

            migrationBuilder.CreateIndex(
                name: "ix_student_import_errors_tenant_id_import_job_id_row_number",
                table: "student_import_errors",
                columns: new[] { "tenant_id", "import_job_id", "row_number" });

            migrationBuilder.CreateIndex(
                name: "ix_student_import_jobs_tenant_id_created_at_utc",
                table: "student_import_jobs",
                columns: new[] { "tenant_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_student_lifecycle_history_tenant_id_student_id_created_at_u",
                table: "student_lifecycle_history",
                columns: new[] { "tenant_id", "student_id", "created_at_utc" });

            migrationBuilder.Sql("""
                ALTER TABLE public.student_lifecycle_history ENABLE ROW LEVEL SECURITY;
                ALTER TABLE public.student_lifecycle_history FORCE ROW LEVEL SECURITY;
                DROP POLICY IF EXISTS tenant_isolation_policy ON public.student_lifecycle_history;
                CREATE POLICY tenant_isolation_policy ON public.student_lifecycle_history
                    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
                    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

                ALTER TABLE public.student_import_jobs ENABLE ROW LEVEL SECURITY;
                ALTER TABLE public.student_import_jobs FORCE ROW LEVEL SECURITY;
                DROP POLICY IF EXISTS tenant_isolation_policy ON public.student_import_jobs;
                CREATE POLICY tenant_isolation_policy ON public.student_import_jobs
                    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
                    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

                ALTER TABLE public.student_import_errors ENABLE ROW LEVEL SECURITY;
                ALTER TABLE public.student_import_errors FORCE ROW LEVEL SECURITY;
                DROP POLICY IF EXISTS tenant_isolation_policy ON public.student_import_errors;
                CREATE POLICY tenant_isolation_policy ON public.student_import_errors
                    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
                    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON public.student_lifecycle_history TO educare_app;
                        GRANT SELECT, INSERT, UPDATE, DELETE ON public.student_import_jobs TO educare_app;
                        GRANT SELECT, INSERT, UPDATE, DELETE ON public.student_import_errors TO educare_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "student_import_errors");

            migrationBuilder.DropTable(
                name: "student_import_jobs");

            migrationBuilder.DropTable(
                name: "student_lifecycle_history");

            migrationBuilder.DropIndex(
                name: "ix_students_tenant_id_linked_user_id",
                table: "students");

            migrationBuilder.DropColumn(
                name: "photo_object_key",
                table: "students");

            migrationBuilder.DropColumn(
                name: "roll_number",
                table: "students");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "student_notes");
        }
    }
}
