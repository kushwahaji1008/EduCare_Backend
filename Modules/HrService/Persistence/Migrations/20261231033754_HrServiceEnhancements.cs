using System;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Hr.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HrServiceEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_employee_leaves_tenant_id_employee_id",
                table: "employee_leaves");

            migrationBuilder.AlterColumn<decimal>(
                name: "annual_quota_days",
                table: "leave_types",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(19,4)",
                oldPrecision: 19,
                oldScale: 4);

            migrationBuilder.AddColumn<decimal>(
                name: "carry_forward_limit_days",
                table: "leave_types",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "leave_types",
                type: "timestamptz",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "leave_types",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "used_days",
                table: "leave_balances",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(19,4)",
                oldPrecision: 19,
                oldScale: 4);

            migrationBuilder.AlterColumn<decimal>(
                name: "allocated_days",
                table: "leave_balances",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(19,4)",
                oldPrecision: 19,
                oldScale: 4);

            migrationBuilder.AddColumn<decimal>(
                name: "carry_forward_days",
                table: "leave_balances",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "pending_days",
                table: "leave_balances",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "leave_balances",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "address",
                table: "employees",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "employees",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "system");

            migrationBuilder.AddColumn<DateOnly>(
                name: "date_of_birth",
                table: "employees",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "emergency_contact_name",
                table: "employees",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "emergency_contact_phone",
                table: "employees",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "employment_type",
                table: "employees",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "FullTime");

            migrationBuilder.AddColumn<string>(
                name: "gender",
                table: "employees",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "last_working_date",
                table: "employees",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "photo_object_key",
                table: "employees",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "qualifications_json",
                table: "employees",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "reporting_manager_id",
                table: "employees",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                table: "employee_shifts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "employee_shifts",
                type: "timestamptz",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "employee_shifts",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_overnight",
                table: "employee_shifts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "employee_shifts",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "assigned_by_user_id",
                table: "employee_shift_assignments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "employee_shift_assignments",
                type: "timestamptz",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<string>(
                name: "notes",
                table: "employee_separations",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "total_days",
                table: "employee_leaves",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(19,4)",
                oldPrecision: 19,
                oldScale: 4);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "cancelled_at_utc",
                table: "employee_leaves",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "half_day_session",
                table: "employee_leaves",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_half_day",
                table: "employee_leaves",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "supporting_document_key",
                table: "employee_leaves",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "employee_leaves",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "notes",
                table: "employee_documents",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "storage_file_id",
                table: "employee_documents",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "uploaded_by_user_id",
                table: "employee_documents",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "account_holder_name",
                table: "employee_compensation_records",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "encrypted_pan",
                table: "employee_compensation_records",
                type: "character varying(1024)",
                maxLength: 1024,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ifsc_last4",
                table: "employee_compensation_records",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pan_last4",
                table: "employee_compensation_records",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "designations",
                type: "timestamptz",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "designations",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "system");

            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "designations",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_teaching",
                table: "designations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "designations",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                table: "departments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "departments",
                type: "timestamptz",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "departments",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "system");

            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "departments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "head_employee_id",
                table: "departments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "departments",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "hr_data_access_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ip_address = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    correlation_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    occurred_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_hr_data_access_logs", x => x.id);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_leave_balances_non_negative",
                table: "leave_balances",
                sql: "allocated_days >= 0 AND used_days >= 0 AND pending_days >= 0");

            migrationBuilder.CreateIndex(
                name: "ix_employee_leaves_tenant_id_employee_id_start_date_end_date",
                table: "employee_leaves",
                columns: new[] { "tenant_id", "employee_id", "start_date", "end_date" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_employee_leaves_total_positive",
                table: "employee_leaves",
                sql: "total_days > 0");

            migrationBuilder.CreateIndex(
                name: "ix_hr_data_access_logs_tenant_id_employee_id_occurred_at_utc",
                table: "hr_data_access_logs",
                columns: new[] { "tenant_id", "employee_id", "occurred_at_utc" });

            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("hr_data_access_logs"));
            migrationBuilder.Sql(RlsMigrationSql.EnforceAppendOnlyForAppRole("hr_data_access_logs"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("hr_data_access_logs"));
            migrationBuilder.DropTable(
                name: "hr_data_access_logs");

            migrationBuilder.DropCheckConstraint(
                name: "ck_leave_balances_non_negative",
                table: "leave_balances");

            migrationBuilder.DropIndex(
                name: "ix_employee_leaves_tenant_id_employee_id_start_date_end_date",
                table: "employee_leaves");

            migrationBuilder.DropCheckConstraint(
                name: "ck_employee_leaves_total_positive",
                table: "employee_leaves");

            migrationBuilder.DropColumn(
                name: "carry_forward_limit_days",
                table: "leave_types");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "leave_types");

            migrationBuilder.DropColumn(
                name: "description",
                table: "leave_types");

            migrationBuilder.DropColumn(
                name: "carry_forward_days",
                table: "leave_balances");

            migrationBuilder.DropColumn(
                name: "pending_days",
                table: "leave_balances");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "leave_balances");

            migrationBuilder.DropColumn(
                name: "address",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "date_of_birth",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "emergency_contact_name",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "emergency_contact_phone",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "employment_type",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "gender",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "last_working_date",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "photo_object_key",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "qualifications_json",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "reporting_manager_id",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "branch_id",
                table: "employee_shifts");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "employee_shifts");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "employee_shifts");

            migrationBuilder.DropColumn(
                name: "is_overnight",
                table: "employee_shifts");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "employee_shifts");

            migrationBuilder.DropColumn(
                name: "assigned_by_user_id",
                table: "employee_shift_assignments");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "employee_shift_assignments");

            migrationBuilder.DropColumn(
                name: "notes",
                table: "employee_separations");

            migrationBuilder.DropColumn(
                name: "cancelled_at_utc",
                table: "employee_leaves");

            migrationBuilder.DropColumn(
                name: "half_day_session",
                table: "employee_leaves");

            migrationBuilder.DropColumn(
                name: "is_half_day",
                table: "employee_leaves");

            migrationBuilder.DropColumn(
                name: "supporting_document_key",
                table: "employee_leaves");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "employee_leaves");

            migrationBuilder.DropColumn(
                name: "notes",
                table: "employee_documents");

            migrationBuilder.DropColumn(
                name: "storage_file_id",
                table: "employee_documents");

            migrationBuilder.DropColumn(
                name: "uploaded_by_user_id",
                table: "employee_documents");

            migrationBuilder.DropColumn(
                name: "account_holder_name",
                table: "employee_compensation_records");

            migrationBuilder.DropColumn(
                name: "encrypted_pan",
                table: "employee_compensation_records");

            migrationBuilder.DropColumn(
                name: "ifsc_last4",
                table: "employee_compensation_records");

            migrationBuilder.DropColumn(
                name: "pan_last4",
                table: "employee_compensation_records");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "designations");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "designations");

            migrationBuilder.DropColumn(
                name: "description",
                table: "designations");

            migrationBuilder.DropColumn(
                name: "is_teaching",
                table: "designations");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "designations");

            migrationBuilder.DropColumn(
                name: "branch_id",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "description",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "head_employee_id",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "departments");

            migrationBuilder.AlterColumn<decimal>(
                name: "annual_quota_days",
                table: "leave_types",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(6,2)",
                oldPrecision: 6,
                oldScale: 2);

            migrationBuilder.AlterColumn<decimal>(
                name: "used_days",
                table: "leave_balances",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(6,2)",
                oldPrecision: 6,
                oldScale: 2);

            migrationBuilder.AlterColumn<decimal>(
                name: "allocated_days",
                table: "leave_balances",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(6,2)",
                oldPrecision: 6,
                oldScale: 2);

            migrationBuilder.AlterColumn<decimal>(
                name: "total_days",
                table: "employee_leaves",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(6,2)",
                oldPrecision: 6,
                oldScale: 2);

            migrationBuilder.CreateIndex(
                name: "ix_employee_leaves_tenant_id_employee_id",
                table: "employee_leaves",
                columns: new[] { "tenant_id", "employee_id" });
        }
    }
}
