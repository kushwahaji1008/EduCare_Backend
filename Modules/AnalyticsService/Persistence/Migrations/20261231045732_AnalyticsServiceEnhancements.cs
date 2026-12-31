using System;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Automation.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AnalyticsServiceEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "error_message",
                table: "report_export_jobs",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "format",
                table: "report_export_jobs",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "csv");

            migrationBuilder.AddColumn<Guid>(
                name: "output_file_id",
                table: "report_export_jobs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "requires_human_review",
                table: "ai_content_drafts",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "ai_usage_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    feature_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    prompt_summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    input_tokens = table.Column<int>(type: "integer", nullable: false),
                    output_tokens = table.Column<int>(type: "integer", nullable: false),
                    total_tokens = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_usage_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "automation_execution_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rule_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rule_version = table.Column<int>(type: "integer", nullable: false),
                    trigger_payload_json = table.Column<string>(type: "jsonb", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    attempt_count = table.Column<short>(type: "smallint", nullable: false),
                    error_message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    executed_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_automation_execution_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "automation_rules",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    trigger_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    trigger_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    conditions_json = table.Column<string>(type: "jsonb", nullable: false),
                    actions_json = table.Column<string>(type: "jsonb", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_automation_rules", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "saved_reports",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                    report_type = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    filters_json = table.Column<string>(type: "jsonb", nullable: false),
                    columns_json = table.Column<string>(type: "jsonb", nullable: false),
                    schedule_cron = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    is_shared = table.Column<bool>(type: "boolean", nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    last_run_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_saved_reports", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tenant_ai_quotas",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monthly_limit_tokens = table.Column<int>(type: "integer", nullable: false),
                    tokens_used_current_month = table.Column<int>(type: "integer", nullable: false),
                    period_key = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tenant_ai_quotas", x => x.tenant_id);
                    table.CheckConstraint("ck_tenant_ai_quotas_non_negative", "tokens_used_current_month >= 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_ai_usage_logs_tenant_id_created_at_utc",
                table: "ai_usage_logs",
                columns: new[] { "tenant_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_automation_execution_logs_tenant_id_rule_id_executed_at_utc",
                table: "automation_execution_logs",
                columns: new[] { "tenant_id", "rule_id", "executed_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_automation_rules_tenant_id_trigger_key_is_active",
                table: "automation_rules",
                columns: new[] { "tenant_id", "trigger_key", "is_active" });

            migrationBuilder.CreateIndex(
                name: "ix_saved_reports_tenant_id_owner_user_id",
                table: "saved_reports",
                columns: new[] { "tenant_id", "owner_user_id" });

            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("ai_usage_logs"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("automation_execution_logs"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("automation_rules"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("saved_reports"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("tenant_ai_quotas"));
            migrationBuilder.Sql(RlsMigrationSql.EnforceAppendOnlyForAppRole("ai_usage_logs"));
            migrationBuilder.Sql(RlsMigrationSql.EnforceAppendOnlyForAppRole("automation_execution_logs"));
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON public.automation_rules, public.saved_reports, public.tenant_ai_quotas TO educare_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("tenant_ai_quotas"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("saved_reports"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("automation_rules"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("automation_execution_logs"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("ai_usage_logs"));

            migrationBuilder.DropTable(
                name: "ai_usage_logs");

            migrationBuilder.DropTable(
                name: "automation_execution_logs");

            migrationBuilder.DropTable(
                name: "automation_rules");

            migrationBuilder.DropTable(
                name: "saved_reports");

            migrationBuilder.DropTable(
                name: "tenant_ai_quotas");

            migrationBuilder.DropColumn(
                name: "error_message",
                table: "report_export_jobs");

            migrationBuilder.DropColumn(
                name: "format",
                table: "report_export_jobs");

            migrationBuilder.DropColumn(
                name: "output_file_id",
                table: "report_export_jobs");

            migrationBuilder.DropColumn(
                name: "requires_human_review",
                table: "ai_content_drafts");
        }
    }
}
