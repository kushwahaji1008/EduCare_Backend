using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Crm.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UpgradeAdmissionsCrm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "campaign_name",
                table: "leads",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "campaign_reference",
                table: "leads",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "created_by_user_id",
                table: "leads",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_contacted_at_utc",
                table: "leads",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "lead_score",
                table: "leads",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "lead_score_band",
                table: "leads",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Cold");

            migrationBuilder.AddColumn<string>(
                name: "normalized_phone",
                table: "leads",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "preferred_contact_method",
                table: "leads",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "score_breakdown_json",
                table: "leads",
                type: "text",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<Guid>(
                name: "updated_by_user_id",
                table: "leads",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                table: "follow_ups",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "completed_at_utc",
                table: "follow_ups",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "rescheduled_from_id",
                table: "follow_ups",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "follow_ups",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Completed");

            migrationBuilder.AddColumn<Guid>(
                name: "batch_id",
                table: "demo_sessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "created_by_user_id",
                table: "demo_sessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ends_at_utc",
                table: "demo_sessions",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "room_id",
                table: "demo_sessions",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "teacher_employee_id",
                table: "demo_sessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "demo_sessions",
                type: "timestamptz",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<Guid>(
                name: "assigned_reviewer_user_id",
                table: "admissions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "created_by_user_id",
                table: "admissions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reviewed_at_utc",
                table: "admissions",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "reviewed_by_user_id",
                table: "admissions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "submitted_at_utc",
                table: "admissions",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "target_class_or_batch_id",
                table: "admissions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "target_session_id",
                table: "admissions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "updated_by_user_id",
                table: "admissions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "action",
                table: "admission_reviews",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Decision");

            migrationBuilder.AddColumn<string>(
                name: "reason",
                table: "admission_reviews",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rejection_reason",
                table: "admission_documents",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "replaced_by_document_id",
                table: "admission_documents",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "reupload_requested",
                table: "admission_documents",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "verified_at_utc",
                table: "admission_documents",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "verified_by_user_id",
                table: "admission_documents",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "program_code",
                table: "admission_checklist_templates",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "admission_communications",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                    application_id = table.Column<Guid>(type: "uuid", nullable: true),
                    channel = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    direction = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    message = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    delivery_status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    external_reference = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    sent_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_admission_communications", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "admission_crm_settings",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    require_verified_docs_before_approval = table.Column<bool>(type: "boolean", nullable: false),
                    allow_duplicate_active_applications = table.Column<bool>(type: "boolean", nullable: false),
                    default_assignment_strategy = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "Manual"),
                    hot_score_threshold = table.Column<int>(type: "integer", nullable: false),
                    warm_score_threshold = table.Column<int>(type: "integer", nullable: false),
                    lost_reasons_json = table.Column<string>(type: "text", nullable: false, defaultValue: "[]"),
                    follow_up_outcomes_json = table.Column<string>(type: "text", nullable: false, defaultValue: "[]"),
                    scoring_weights_json = table.Column<string>(type: "text", nullable: false, defaultValue: "{}"),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_admission_crm_settings", x => x.tenant_id);
                });

            migrationBuilder.CreateTable(
                name: "admission_enrollment_records",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    application_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: true),
                    guardian_id = table.Column<Guid>(type: "uuid", nullable: true),
                    enrollment_id = table.Column<Guid>(type: "uuid", nullable: true),
                    admission_number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    enrollment_reference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    error_message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_admission_enrollment_records", x => x.id);
                    table.ForeignKey(
                        name: "fk_admission_enrollment_records_admissions_tenant_id_applicati",
                        columns: x => new { x.tenant_id, x.application_id },
                        principalTable: "admissions",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "admission_status_history",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entity_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    previous_status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    new_status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    changed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    changed_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_admission_status_history", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "lead_assignment_history",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: false),
                    previous_counsellor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    new_counsellor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    assigned_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    strategy = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    assigned_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lead_assignment_history", x => x.id);
                    table.ForeignKey(
                        name: "fk_lead_assignment_history_leads_tenant_id_lead_id",
                        columns: x => new { x.tenant_id, x.lead_id },
                        principalTable: "leads",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_leads_tenant_id_branch_id_assigned_counsellor_user_id",
                table: "leads",
                columns: new[] { "tenant_id", "branch_id", "assigned_counsellor_user_id" });

            migrationBuilder.CreateIndex(
                name: "ix_leads_tenant_id_normalized_phone",
                table: "leads",
                columns: new[] { "tenant_id", "normalized_phone" });

            migrationBuilder.CreateIndex(
                name: "ix_follow_ups_tenant_id_status_scheduled_next_at_utc",
                table: "follow_ups",
                columns: new[] { "tenant_id", "status", "scheduled_next_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_demo_sessions_tenant_id_room_id_scheduled_at_utc",
                table: "demo_sessions",
                columns: new[] { "tenant_id", "room_id", "scheduled_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_demo_sessions_tenant_id_teacher_employee_id_scheduled_at_utc",
                table: "demo_sessions",
                columns: new[] { "tenant_id", "teacher_employee_id", "scheduled_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_admissions_tenant_id_branch_id_status",
                table: "admissions",
                columns: new[] { "tenant_id", "branch_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_admission_communications_tenant_id_application_id_sent_at_u",
                table: "admission_communications",
                columns: new[] { "tenant_id", "application_id", "sent_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_admission_communications_tenant_id_lead_id_sent_at_utc",
                table: "admission_communications",
                columns: new[] { "tenant_id", "lead_id", "sent_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_admission_enrollment_records_tenant_id_application_id",
                table: "admission_enrollment_records",
                columns: new[] { "tenant_id", "application_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_admission_status_history_tenant_id_entity_type_entity_id_ch",
                table: "admission_status_history",
                columns: new[] { "tenant_id", "entity_type", "entity_id", "changed_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_lead_assignment_history_tenant_id_lead_id_assigned_at_utc",
                table: "lead_assignment_history",
                columns: new[] { "tenant_id", "lead_id", "assigned_at_utc" });

            migrationBuilder.Sql("""
                UPDATE public.leads
                SET normalized_phone = regexp_replace(phone, '\D', '', 'g')
                WHERE normalized_phone = '';

                DO $$
                DECLARE
                    v_tbl text;
                BEGIN
                    FOREACH v_tbl IN ARRAY ARRAY[
                        'lead_assignment_history',
                        'admission_status_history',
                        'admission_communications',
                        'admission_enrollment_records',
                        'admission_crm_settings'
                    ]
                    LOOP
                        EXECUTE format('ALTER TABLE public.%I ENABLE ROW LEVEL SECURITY;', v_tbl);
                        EXECUTE format('ALTER TABLE public.%I FORCE ROW LEVEL SECURITY;', v_tbl);
                        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I;', v_tbl || '_tenant_isolation', v_tbl);
                        EXECUTE format(
                            'CREATE POLICY %I ON public.%I USING (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid) WITH CHECK (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid);',
                            v_tbl || '_tenant_isolation', v_tbl);
                    END LOOP;
                END
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "admission_communications");

            migrationBuilder.DropTable(
                name: "admission_crm_settings");

            migrationBuilder.DropTable(
                name: "admission_enrollment_records");

            migrationBuilder.DropTable(
                name: "admission_status_history");

            migrationBuilder.DropTable(
                name: "lead_assignment_history");

            migrationBuilder.DropIndex(
                name: "ix_leads_tenant_id_branch_id_assigned_counsellor_user_id",
                table: "leads");

            migrationBuilder.DropIndex(
                name: "ix_leads_tenant_id_normalized_phone",
                table: "leads");

            migrationBuilder.DropIndex(
                name: "ix_follow_ups_tenant_id_status_scheduled_next_at_utc",
                table: "follow_ups");

            migrationBuilder.DropIndex(
                name: "ix_demo_sessions_tenant_id_room_id_scheduled_at_utc",
                table: "demo_sessions");

            migrationBuilder.DropIndex(
                name: "ix_demo_sessions_tenant_id_teacher_employee_id_scheduled_at_utc",
                table: "demo_sessions");

            migrationBuilder.DropIndex(
                name: "ix_admissions_tenant_id_branch_id_status",
                table: "admissions");

            migrationBuilder.DropColumn(
                name: "campaign_name",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "campaign_reference",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "created_by_user_id",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "last_contacted_at_utc",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "lead_score",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "lead_score_band",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "normalized_phone",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "preferred_contact_method",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "score_breakdown_json",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "updated_by_user_id",
                table: "leads");

            migrationBuilder.DropColumn(
                name: "branch_id",
                table: "follow_ups");

            migrationBuilder.DropColumn(
                name: "completed_at_utc",
                table: "follow_ups");

            migrationBuilder.DropColumn(
                name: "rescheduled_from_id",
                table: "follow_ups");

            migrationBuilder.DropColumn(
                name: "status",
                table: "follow_ups");

            migrationBuilder.DropColumn(
                name: "batch_id",
                table: "demo_sessions");

            migrationBuilder.DropColumn(
                name: "created_by_user_id",
                table: "demo_sessions");

            migrationBuilder.DropColumn(
                name: "ends_at_utc",
                table: "demo_sessions");

            migrationBuilder.DropColumn(
                name: "room_id",
                table: "demo_sessions");

            migrationBuilder.DropColumn(
                name: "teacher_employee_id",
                table: "demo_sessions");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "demo_sessions");

            migrationBuilder.DropColumn(
                name: "assigned_reviewer_user_id",
                table: "admissions");

            migrationBuilder.DropColumn(
                name: "created_by_user_id",
                table: "admissions");

            migrationBuilder.DropColumn(
                name: "reviewed_at_utc",
                table: "admissions");

            migrationBuilder.DropColumn(
                name: "reviewed_by_user_id",
                table: "admissions");

            migrationBuilder.DropColumn(
                name: "submitted_at_utc",
                table: "admissions");

            migrationBuilder.DropColumn(
                name: "target_class_or_batch_id",
                table: "admissions");

            migrationBuilder.DropColumn(
                name: "target_session_id",
                table: "admissions");

            migrationBuilder.DropColumn(
                name: "updated_by_user_id",
                table: "admissions");

            migrationBuilder.DropColumn(
                name: "action",
                table: "admission_reviews");

            migrationBuilder.DropColumn(
                name: "reason",
                table: "admission_reviews");

            migrationBuilder.DropColumn(
                name: "rejection_reason",
                table: "admission_documents");

            migrationBuilder.DropColumn(
                name: "replaced_by_document_id",
                table: "admission_documents");

            migrationBuilder.DropColumn(
                name: "reupload_requested",
                table: "admission_documents");

            migrationBuilder.DropColumn(
                name: "verified_at_utc",
                table: "admission_documents");

            migrationBuilder.DropColumn(
                name: "verified_by_user_id",
                table: "admission_documents");

            migrationBuilder.DropColumn(
                name: "program_code",
                table: "admission_checklist_templates");
        }
    }
}
