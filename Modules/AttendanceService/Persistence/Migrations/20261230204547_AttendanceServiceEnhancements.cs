using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCare.Modules.Attendance.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AttendanceServiceEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "student_attendance",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "error_summary_json",
                table: "attendance_sync_logs",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "academic_session_id",
                table: "attendance_sessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "attendance_sessions",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "period_id",
                table: "attendance_sessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "scope_id",
                table: "attendance_sessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "scope_type",
                table: "attendance_sessions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "section");

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "attendance_sessions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "draft");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "submitted_at_utc",
                table: "attendance_sessions",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "attendance_sessions",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "device_code",
                table: "attendance_devices",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64);

            migrationBuilder.AddColumn<string>(
                name: "api_key_hash",
                table: "attendance_devices",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "api_key_id",
                table: "attendance_devices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "attendance_devices",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "student_id",
                table: "attendance_corrections",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_attendance_sessions_tenant_id_scope_id_status",
                table: "attendance_sessions",
                columns: new[] { "tenant_id", "scope_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_attendance_devices_api_key_hash",
                table: "attendance_devices",
                column: "api_key_hash");

            migrationBuilder.CreateIndex(
                name: "ix_attendance_corrections_tenant_id_student_id",
                table: "attendance_corrections",
                columns: new[] { "tenant_id", "student_id" });

            migrationBuilder.Sql("""
                UPDATE public.attendance_sessions
                SET status = CASE WHEN is_locked THEN 'locked' ELSE 'draft' END,
                    scope_type = CASE WHEN section_id IS NOT NULL THEN 'section' WHEN batch_id IS NOT NULL THEN 'batch' ELSE 'event' END,
                    scope_id = COALESCE(section_id, batch_id)
                WHERE scope_id IS NULL AND (section_id IS NOT NULL OR batch_id IS NOT NULL);
                """);
            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX IF NOT EXISTS ux_attendance_sessions_date_scope_period
                    ON public.attendance_sessions (
                        tenant_id,
                        session_date,
                        scope_type,
                        COALESCE(scope_id, '00000000-0000-0000-0000-000000000000'::uuid),
                        COALESCE(period_id, '00000000-0000-0000-0000-000000000000'::uuid));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS public.ux_attendance_sessions_date_scope_period;");
            migrationBuilder.DropIndex(
                name: "ix_attendance_sessions_tenant_id_scope_id_status",
                table: "attendance_sessions");

            migrationBuilder.DropIndex(
                name: "ix_attendance_devices_api_key_hash",
                table: "attendance_devices");

            migrationBuilder.DropIndex(
                name: "ix_attendance_corrections_tenant_id_student_id",
                table: "attendance_corrections");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "student_attendance");

            migrationBuilder.DropColumn(
                name: "error_summary_json",
                table: "attendance_sync_logs");

            migrationBuilder.DropColumn(
                name: "academic_session_id",
                table: "attendance_sessions");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "attendance_sessions");

            migrationBuilder.DropColumn(
                name: "period_id",
                table: "attendance_sessions");

            migrationBuilder.DropColumn(
                name: "scope_id",
                table: "attendance_sessions");

            migrationBuilder.DropColumn(
                name: "scope_type",
                table: "attendance_sessions");

            migrationBuilder.DropColumn(
                name: "status",
                table: "attendance_sessions");

            migrationBuilder.DropColumn(
                name: "submitted_at_utc",
                table: "attendance_sessions");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "attendance_sessions");

            migrationBuilder.DropColumn(
                name: "api_key_hash",
                table: "attendance_devices");

            migrationBuilder.DropColumn(
                name: "api_key_id",
                table: "attendance_devices");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "attendance_devices");

            migrationBuilder.DropColumn(
                name: "student_id",
                table: "attendance_corrections");

            migrationBuilder.AlterColumn<string>(
                name: "device_code",
                table: "attendance_devices",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(80)",
                oldMaxLength: 80);
        }
    }
}
