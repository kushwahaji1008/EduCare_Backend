using System;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Payroll.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PayrollServiceEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_payroll_runs_tenant_id_year_month",
                table: "payroll_runs");

            migrationBuilder.DropIndex(
                name: "ix_payroll_items_tenant_id_payroll_run_id",
                table: "payroll_items");

            migrationBuilder.AddColumn<string>(
                name: "calculation_type",
                table: "salary_components",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Fixed");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "salary_components",
                type: "timestamptz",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<bool>(
                name: "eligible_for_lop",
                table: "salary_components",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "formula_expression",
                table: "salary_components",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_taxable",
                table: "salary_components",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "salary_components",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                table: "payroll_runs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "decision_notes",
                table: "payroll_runs",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "monthly_divisor",
                table: "payroll_runs",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "overtime_hourly_rate",
                table: "payroll_runs",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "run_code",
                table: "payroll_runs",
                type: "character varying(48)",
                maxLength: 48,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "submitted_at_utc",
                table: "payroll_runs",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "total_deductions",
                table: "payroll_runs",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "total_employer_contributions",
                table: "payroll_runs",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "total_gross",
                table: "payroll_runs",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "total_net_pay",
                table: "payroll_runs",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "payroll_runs",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "adjustment_deductions",
                table: "payroll_items",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "adjustment_earnings",
                table: "payroll_items",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "bank_account_last4",
                table: "payroll_items",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "department_name",
                table: "payroll_items",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "designation_name",
                table: "payroll_items",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "employee_code",
                table: "payroll_items",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "employee_name",
                table: "payroll_items",
                type: "character varying(160)",
                maxLength: 160,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "employer_contributions",
                table: "payroll_items",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "hold_reason",
                table: "payroll_items",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_payment_on_hold",
                table: "payroll_items",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "lop_days",
                table: "payroll_items",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "overtime_hours",
                table: "payroll_items",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "payable_days",
                table: "payroll_items",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "payslip_object_key",
                table: "payroll_items",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "snapshot_json",
                table: "payroll_items",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "ak_salary_components_tenant_id",
                table: "salary_components",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.CreateTable(
                name: "payroll_bank_export_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payroll_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exported_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_count = table.Column<int>(type: "integer", nullable: false),
                    total_payout = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    format = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    storage_object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    correlation_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    exported_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payroll_bank_export_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "payroll_run_adjustments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payroll_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payroll_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    adjustment_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payroll_run_adjustments", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "salary_structures",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_salary_structures", x => x.id);
                    table.UniqueConstraint("ak_salary_structures_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "statutory_rule_configs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    jurisdiction = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    contribution_side = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    rate_percent = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false),
                    wage_ceiling = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    threshold_amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    max_contribution = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    effective_from = table.Column<DateOnly>(type: "date", nullable: false),
                    effective_to = table.Column<DateOnly>(type: "date", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_statutory_rule_configs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "employee_salary_assignments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    salary_structure_id = table.Column<Guid>(type: "uuid", nullable: false),
                    gross_monthly_amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    component_overrides_json = table.Column<string>(type: "jsonb", nullable: true),
                    effective_from = table.Column<DateOnly>(type: "date", nullable: false),
                    effective_to = table.Column<DateOnly>(type: "date", nullable: true),
                    assigned_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_employee_salary_assignments", x => x.id);
                    table.ForeignKey(
                        name: "fk_employee_salary_assignments_salary_structures_tenant_id_sal",
                        columns: x => new { x.tenant_id, x.salary_structure_id },
                        principalTable: "salary_structures",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "salary_structure_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    salary_structure_id = table.Column<Guid>(type: "uuid", nullable: false),
                    salary_component_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    formula_expression = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_salary_structure_items", x => x.id);
                    table.ForeignKey(
                        name: "fk_salary_structure_items_salary_components_tenant_id_salary_c",
                        columns: x => new { x.tenant_id, x.salary_component_id },
                        principalTable: "salary_components",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_salary_structure_items_salary_structures_tenant_id_salary_s",
                        columns: x => new { x.tenant_id, x.salary_structure_id },
                        principalTable: "salary_structures",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_payroll_runs_tenant_id_year_month",
                table: "payroll_runs",
                columns: new[] { "tenant_id", "year", "month" });

            migrationBuilder.CreateIndex(
                name: "ix_payroll_items_tenant_id_payroll_run_id_employee_id",
                table: "payroll_items",
                columns: new[] { "tenant_id", "payroll_run_id", "employee_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_employee_salary_assignments_tenant_id_employee_id_effective",
                table: "employee_salary_assignments",
                columns: new[] { "tenant_id", "employee_id", "effective_from" });

            migrationBuilder.CreateIndex(
                name: "ix_employee_salary_assignments_tenant_id_salary_structure_id",
                table: "employee_salary_assignments",
                columns: new[] { "tenant_id", "salary_structure_id" });

            migrationBuilder.CreateIndex(
                name: "ix_payroll_bank_export_logs_tenant_id_payroll_run_id_exported_",
                table: "payroll_bank_export_logs",
                columns: new[] { "tenant_id", "payroll_run_id", "exported_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_payroll_run_adjustments_tenant_id_payroll_run_id_payroll_it",
                table: "payroll_run_adjustments",
                columns: new[] { "tenant_id", "payroll_run_id", "payroll_item_id" });

            migrationBuilder.CreateIndex(
                name: "ix_salary_structure_items_tenant_id_salary_component_id",
                table: "salary_structure_items",
                columns: new[] { "tenant_id", "salary_component_id" });

            migrationBuilder.CreateIndex(
                name: "ix_salary_structure_items_tenant_id_salary_structure_id_salary",
                table: "salary_structure_items",
                columns: new[] { "tenant_id", "salary_structure_id", "salary_component_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_salary_structures_tenant_id_code",
                table: "salary_structures",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_statutory_rule_configs_tenant_id_code_effective_from",
                table: "statutory_rule_configs",
                columns: new[] { "tenant_id", "code", "effective_from" });

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX IF NOT EXISTS ux_payroll_runs_tenant_branch_period_active
                    ON public.payroll_runs (tenant_id, COALESCE(branch_id, '00000000-0000-0000-0000-000000000000'::uuid), year, month)
                    WHERE status <> 'Rejected';
                """);
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("salary_structures"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("salary_structure_items"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("employee_salary_assignments"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("statutory_rule_configs"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("payroll_run_adjustments"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("payroll_bank_export_logs"));
            migrationBuilder.Sql(RlsMigrationSql.EnforceAppendOnlyForAppRole("payroll_bank_export_logs"));
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON public.salary_structures, public.salary_structure_items, public.employee_salary_assignments, public.statutory_rule_configs, public.payroll_run_adjustments TO educare_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS public.ux_payroll_runs_tenant_branch_period_active;");
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("payroll_bank_export_logs"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("payroll_run_adjustments"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("statutory_rule_configs"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("employee_salary_assignments"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("salary_structure_items"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("salary_structures"));

            migrationBuilder.DropTable(
                name: "employee_salary_assignments");

            migrationBuilder.DropTable(
                name: "payroll_bank_export_logs");

            migrationBuilder.DropTable(
                name: "payroll_run_adjustments");

            migrationBuilder.DropTable(
                name: "salary_structure_items");

            migrationBuilder.DropTable(
                name: "statutory_rule_configs");

            migrationBuilder.DropTable(
                name: "salary_structures");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_salary_components_tenant_id",
                table: "salary_components");

            migrationBuilder.DropIndex(
                name: "ix_payroll_runs_tenant_id_year_month",
                table: "payroll_runs");

            migrationBuilder.DropIndex(
                name: "ix_payroll_items_tenant_id_payroll_run_id_employee_id",
                table: "payroll_items");

            migrationBuilder.DropColumn(
                name: "calculation_type",
                table: "salary_components");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "salary_components");

            migrationBuilder.DropColumn(
                name: "eligible_for_lop",
                table: "salary_components");

            migrationBuilder.DropColumn(
                name: "formula_expression",
                table: "salary_components");

            migrationBuilder.DropColumn(
                name: "is_taxable",
                table: "salary_components");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "salary_components");

            migrationBuilder.DropColumn(
                name: "branch_id",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "decision_notes",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "monthly_divisor",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "overtime_hourly_rate",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "run_code",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "submitted_at_utc",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "total_deductions",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "total_employer_contributions",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "total_gross",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "total_net_pay",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "payroll_runs");

            migrationBuilder.DropColumn(
                name: "adjustment_deductions",
                table: "payroll_items");

            migrationBuilder.DropColumn(
                name: "adjustment_earnings",
                table: "payroll_items");

            migrationBuilder.DropColumn(
                name: "bank_account_last4",
                table: "payroll_items");

            migrationBuilder.DropColumn(
                name: "department_name",
                table: "payroll_items");

            migrationBuilder.DropColumn(
                name: "designation_name",
                table: "payroll_items");

            migrationBuilder.DropColumn(
                name: "employee_code",
                table: "payroll_items");

            migrationBuilder.DropColumn(
                name: "employee_name",
                table: "payroll_items");

            migrationBuilder.DropColumn(
                name: "employer_contributions",
                table: "payroll_items");

            migrationBuilder.DropColumn(
                name: "hold_reason",
                table: "payroll_items");

            migrationBuilder.DropColumn(
                name: "is_payment_on_hold",
                table: "payroll_items");

            migrationBuilder.DropColumn(
                name: "lop_days",
                table: "payroll_items");

            migrationBuilder.DropColumn(
                name: "overtime_hours",
                table: "payroll_items");

            migrationBuilder.DropColumn(
                name: "payable_days",
                table: "payroll_items");

            migrationBuilder.DropColumn(
                name: "payslip_object_key",
                table: "payroll_items");

            migrationBuilder.DropColumn(
                name: "snapshot_json",
                table: "payroll_items");

            migrationBuilder.CreateIndex(
                name: "ix_payroll_runs_tenant_id_year_month",
                table: "payroll_runs",
                columns: new[] { "tenant_id", "year", "month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_payroll_items_tenant_id_payroll_run_id",
                table: "payroll_items",
                columns: new[] { "tenant_id", "payroll_run_id" });
        }
    }
}
