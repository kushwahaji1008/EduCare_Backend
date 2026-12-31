using System;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Attendance.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "attendance_devices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    device_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    label = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    encrypted_shared_secret = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    last_sync_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_attendance_devices", x => x.id);
                    table.UniqueConstraint("ak_attendance_devices_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "attendance_policies",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    shortage_threshold_percent = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    correction_window_days = table.Column<int>(type: "integer", nullable: false),
                    late_present_weight = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    half_day_present_weight = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    count_excused_as_present = table.Column<bool>(type: "boolean", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_attendance_policies", x => x.tenant_id);
                });

            migrationBuilder.CreateTable(
                name: "attendance_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    session_date = table.Column<DateOnly>(type: "date", nullable: false),
                    section_id = table.Column<Guid>(type: "uuid", nullable: true),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    timetable_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                    event_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_locked = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_attendance_sessions", x => x.id);
                    table.UniqueConstraint("ak_attendance_sessions_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "employee_attendance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    work_date = table.Column<DateOnly>(type: "date", nullable: false),
                    checked_in_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    checked_out_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    late_minutes = table.Column<int>(type: "integer", nullable: false),
                    early_leave_minutes = table.Column<int>(type: "integer", nullable: false),
                    is_on_approved_leave = table.Column<bool>(type: "boolean", nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    source = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_employee_attendance", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "attendance_sync_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_id = table.Column<Guid>(type: "uuid", nullable: false),
                    received_count = table.Column<int>(type: "integer", nullable: false),
                    accepted_count = table.Column<int>(type: "integer", nullable: false),
                    duplicate_count = table.Column<int>(type: "integer", nullable: false),
                    rejected_count = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    error_summary = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    synced_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_attendance_sync_logs", x => x.id);
                    table.ForeignKey(
                        name: "fk_attendance_sync_logs_attendance_devices_tenant_id_device_id",
                        columns: x => new { x.tenant_id, x.device_id },
                        principalTable: "attendance_devices",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "student_attendance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attendance_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    marked_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    marked_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_attendance", x => x.id);
                    table.UniqueConstraint("ak_student_attendance_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_student_attendance_attendance_sessions_tenant_id_attendance",
                        columns: x => new { x.tenant_id, x.attendance_session_id },
                        principalTable: "attendance_sessions",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "attendance_corrections",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_attendance_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    before_status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    after_status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    before_remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    after_remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    approver_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    approver_remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    requested_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    decided_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_attendance_corrections", x => x.id);
                    table.ForeignKey(
                        name: "fk_attendance_corrections_student_attendance_tenant_id_student",
                        columns: x => new { x.tenant_id, x.student_attendance_id },
                        principalTable: "student_attendance",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_attendance_corrections_tenant_id_status",
                table: "attendance_corrections",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_attendance_corrections_tenant_id_student_attendance_id",
                table: "attendance_corrections",
                columns: new[] { "tenant_id", "student_attendance_id" });

            migrationBuilder.CreateIndex(
                name: "ix_attendance_devices_tenant_id_device_code",
                table: "attendance_devices",
                columns: new[] { "tenant_id", "device_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_attendance_sessions_tenant_id_session_date_branch_id",
                table: "attendance_sessions",
                columns: new[] { "tenant_id", "session_date", "branch_id" });

            migrationBuilder.CreateIndex(
                name: "ix_attendance_sync_logs_tenant_id_device_id_synced_at_utc",
                table: "attendance_sync_logs",
                columns: new[] { "tenant_id", "device_id", "synced_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_employee_attendance_tenant_id_employee_id_work_date",
                table: "employee_attendance",
                columns: new[] { "tenant_id", "employee_id", "work_date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_student_attendance_tenant_id_student_id",
                table: "student_attendance",
                columns: new[] { "tenant_id", "student_id" });

            migrationBuilder.CreateIndex(
                name: "ux_student_attendance_session_student",
                table: "student_attendance",
                columns: new[] { "tenant_id", "attendance_session_id", "student_id" },
                unique: true);

            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("attendance_policies"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("attendance_sessions"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("student_attendance"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("attendance_corrections"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("employee_attendance"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("attendance_devices"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("attendance_sync_logs"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("attendance_sync_logs"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("attendance_devices"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("employee_attendance"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("attendance_corrections"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("student_attendance"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("attendance_sessions"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("attendance_policies"));
            migrationBuilder.DropTable(
                name: "attendance_corrections");

            migrationBuilder.DropTable(
                name: "attendance_policies");

            migrationBuilder.DropTable(
                name: "attendance_sync_logs");

            migrationBuilder.DropTable(
                name: "employee_attendance");

            migrationBuilder.DropTable(
                name: "student_attendance");

            migrationBuilder.DropTable(
                name: "attendance_devices");

            migrationBuilder.DropTable(
                name: "attendance_sessions");
        }
    }
}
