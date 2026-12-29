#pragma warning disable CA1861
using System;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCore.Modules.Automation.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialAutomation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ai_content_drafts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    content_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    prompt_summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    generated_content = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    provider_model = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    requested_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reviewed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    reviewed_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_content_drafts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "ai_tool_invocation_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tool_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    allowed = table.Column<bool>(type: "boolean", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    invoked_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_tool_invocation_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "approval_flow_templates",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    entity_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    steps_json = table.Column<string>(type: "jsonb", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_approval_flow_templates", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "custom_field_definitions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entity_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    field_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    label = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    data_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    is_required = table.Column<bool>(type: "boolean", nullable: false),
                    options_json = table.Column<string>(type: "jsonb", nullable: true),
                    allow_export = table.Column<bool>(type: "boolean", nullable: false),
                    read_permission_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_custom_field_definitions", x => x.id);
                    table.UniqueConstraint("ak_custom_field_definitions_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "report_export_jobs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    report_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    filters_json = table.Column<string>(type: "jsonb", nullable: false),
                    requested_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requires_approval = table.Column<bool>(type: "boolean", nullable: false),
                    approved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    row_count = table.Column<int>(type: "integer", nullable: false),
                    watermark_text = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    output_object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    decided_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_report_export_jobs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "workflow_definitions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    trigger_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    event_type_or_cron = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    conditions_json = table.Column<string>(type: "jsonb", nullable: false),
                    actions_json = table.Column<string>(type: "jsonb", nullable: false),
                    service_identity = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    bounded_permission_csv = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_workflow_definitions", x => x.id);
                    table.UniqueConstraint("ak_workflow_definitions_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "custom_field_values",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    custom_field_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value_json = table.Column<string>(type: "jsonb", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_custom_field_values", x => x.id);
                    table.ForeignKey(
                        name: "fk_custom_field_values_custom_field_definitions_tenant_id_cust",
                        columns: x => new { x.tenant_id, x.custom_field_definition_id },
                        principalTable: "custom_field_definitions",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "workflow_executions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    workflow_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    workflow_version = table.Column<int>(type: "integer", nullable: false),
                    trigger_ref = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    service_identity = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    error_diagnostics = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    started_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_workflow_executions", x => x.id);
                    table.UniqueConstraint("ak_workflow_executions_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_workflow_executions_workflow_definitions_tenant_id_workflow",
                        columns: x => new { x.tenant_id, x.workflow_definition_id },
                        principalTable: "workflow_definitions",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "workflow_step_executions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    workflow_execution_id = table.Column<Guid>(type: "uuid", nullable: false),
                    step_index = table.Column<int>(type: "integer", nullable: false),
                    action_type = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    diagnostics = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    executed_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_workflow_step_executions", x => x.id);
                    table.ForeignKey(
                        name: "fk_workflow_step_executions_workflow_executions_tenant_id_work",
                        columns: x => new { x.tenant_id, x.workflow_execution_id },
                        principalTable: "workflow_executions",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ai_tool_invocation_logs_tenant_id_invoked_at_utc",
                table: "ai_tool_invocation_logs",
                columns: new[] { "tenant_id", "invoked_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_approval_flow_templates_tenant_id_code",
                table: "approval_flow_templates",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_custom_field_definitions_tenant_id_entity_type_field_key",
                table: "custom_field_definitions",
                columns: new[] { "tenant_id", "entity_type", "field_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_custom_field_values_tenant_id_custom_field_definition_id_en",
                table: "custom_field_values",
                columns: new[] { "tenant_id", "custom_field_definition_id", "entity_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_report_export_jobs_tenant_id_status_created_at_utc",
                table: "report_export_jobs",
                columns: new[] { "tenant_id", "status", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_workflow_definitions_tenant_id_code_version",
                table: "workflow_definitions",
                columns: new[] { "tenant_id", "code", "version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_workflow_executions_tenant_id_workflow_definition_id",
                table: "workflow_executions",
                columns: new[] { "tenant_id", "workflow_definition_id" });

            migrationBuilder.CreateIndex(
                name: "ix_workflow_step_executions_tenant_id_workflow_execution_id",
                table: "workflow_step_executions",
                columns: new[] { "tenant_id", "workflow_execution_id" });

            // SEC-TEN-002: Enable and FORCE PostgreSQL RLS on all 9 Automation tables
            string[] tenantTables =
            [
                "ai_content_drafts",
                "ai_tool_invocation_logs",
                "approval_flow_templates",
                "custom_field_definitions",
                "custom_field_values",
                "report_export_jobs",
                "workflow_definitions",
                "workflow_executions",
                "workflow_step_executions"
            ];

            foreach (string table in tenantTables)
            {
                migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls(table));
            }

            // FR-AI-001: Keep AI tool boundary invocation logs append-only for educore_app
            migrationBuilder.Sql(RlsMigrationSql.EnforceAppendOnlyForAppRole("ai_tool_invocation_logs"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            string[] allTables =
            [
                "ai_content_drafts",
                "ai_tool_invocation_logs",
                "approval_flow_templates",
                "custom_field_definitions",
                "custom_field_values",
                "report_export_jobs",
                "workflow_definitions",
                "workflow_executions",
                "workflow_step_executions"
            ];

            foreach (string table in allTables)
            {
                migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls(table));
            }

            migrationBuilder.DropTable(
                name: "ai_content_drafts");

            migrationBuilder.DropTable(
                name: "ai_tool_invocation_logs");

            migrationBuilder.DropTable(
                name: "approval_flow_templates");

            migrationBuilder.DropTable(
                name: "custom_field_values");

            migrationBuilder.DropTable(
                name: "report_export_jobs");

            migrationBuilder.DropTable(
                name: "workflow_step_executions");

            migrationBuilder.DropTable(
                name: "custom_field_definitions");

            migrationBuilder.DropTable(
                name: "workflow_executions");

            migrationBuilder.DropTable(
                name: "workflow_definitions");
        }
    }
}
