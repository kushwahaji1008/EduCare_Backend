using System;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCore.Modules.Crm.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCrm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "admission_checklist_templates",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    display_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    is_required = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_admission_checklist_templates", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "file_scan_results",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    storage_object_key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    engine_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    verdict = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    signature_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    scanned_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_file_scan_results", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "lead_sources",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lead_sources", x => x.id);
                    table.UniqueConstraint("ak_lead_sources_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "leads",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_id = table.Column<Guid>(type: "uuid", nullable: true),
                    inquiry_number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    student_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    guardian_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    target_program = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    capture_channel = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    priority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    assigned_counsellor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lost_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    next_follow_up_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leads", x => x.id);
                    table.UniqueConstraint("ak_leads_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_leads_lead_sources_tenant_id_source_id",
                        columns: x => new { x.tenant_id, x.source_id },
                        principalTable: "lead_sources",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "admissions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                    application_number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    applicant_first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    applicant_last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    date_of_birth = table.Column<DateOnly>(type: "date", nullable: true),
                    gender = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    applicant_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    applicant_phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    academic_session_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    target_class_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    target_section_name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    target_course_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    target_batch_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    primary_guardian_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    primary_guardian_relationship = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    primary_guardian_phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    primary_guardian_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    enrolled_student_id = table.Column<Guid>(type: "uuid", nullable: true),
                    assigned_admission_number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    decision_remarks = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_admissions", x => x.id);
                    table.UniqueConstraint("ak_admissions_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_admissions_leads_tenant_id_lead_id",
                        columns: x => new { x.tenant_id, x.lead_id },
                        principalTable: "leads",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "demo_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    topic = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    faculty_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    scheduled_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    feedback = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_demo_sessions", x => x.id);
                    table.ForeignKey(
                        name: "fk_demo_sessions_leads_tenant_id_lead_id",
                        columns: x => new { x.tenant_id, x.lead_id },
                        principalTable: "leads",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "follow_ups",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    channel = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    summary = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: false),
                    outcome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    scheduled_next_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    occurred_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_follow_ups", x => x.id);
                    table.ForeignKey(
                        name: "fk_follow_ups_leads_tenant_id_lead_id",
                        columns: x => new { x.tenant_id, x.lead_id },
                        principalTable: "leads",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "admission_documents",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    admission_id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    original_file_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    storage_object_key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    content_type = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    sha256checksum = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    scan_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    verification_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    uploaded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    uploaded_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_admission_documents", x => x.id);
                    table.ForeignKey(
                        name: "fk_admission_documents_admissions_tenant_id_admission_id",
                        columns: x => new { x.tenant_id, x.admission_id },
                        principalTable: "admissions",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "admission_reviews",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    admission_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reviewer_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    to_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    remarks = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    reviewed_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_admission_reviews", x => x.id);
                    table.ForeignKey(
                        name: "fk_admission_reviews_admissions_tenant_id_admission_id",
                        columns: x => new { x.tenant_id, x.admission_id },
                        principalTable: "admissions",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_admission_checklist_templates_tenant_id_document_type",
                table: "admission_checklist_templates",
                columns: new[] { "tenant_id", "document_type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_admission_documents_tenant_id_admission_id",
                table: "admission_documents",
                columns: new[] { "tenant_id", "admission_id" });

            migrationBuilder.CreateIndex(
                name: "ix_admission_reviews_tenant_id_admission_id_reviewed_at_utc",
                table: "admission_reviews",
                columns: new[] { "tenant_id", "admission_id", "reviewed_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_admissions_tenant_id_application_number",
                table: "admissions",
                columns: new[] { "tenant_id", "application_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_admissions_tenant_id_lead_id",
                table: "admissions",
                columns: new[] { "tenant_id", "lead_id" });

            migrationBuilder.CreateIndex(
                name: "ix_admissions_tenant_id_status",
                table: "admissions",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_demo_sessions_tenant_id_lead_id",
                table: "demo_sessions",
                columns: new[] { "tenant_id", "lead_id" });

            migrationBuilder.CreateIndex(
                name: "ix_demo_sessions_tenant_id_scheduled_at_utc",
                table: "demo_sessions",
                columns: new[] { "tenant_id", "scheduled_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_file_scan_results_tenant_id_storage_object_key",
                table: "file_scan_results",
                columns: new[] { "tenant_id", "storage_object_key" });

            migrationBuilder.CreateIndex(
                name: "ix_follow_ups_tenant_id_lead_id_occurred_at_utc",
                table: "follow_ups",
                columns: new[] { "tenant_id", "lead_id", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_lead_sources_tenant_id_code",
                table: "lead_sources",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_leads_tenant_id_inquiry_number",
                table: "leads",
                columns: new[] { "tenant_id", "inquiry_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_leads_tenant_id_source_id",
                table: "leads",
                columns: new[] { "tenant_id", "source_id" });

            migrationBuilder.CreateIndex(
                name: "ix_leads_tenant_id_status_next_follow_up_at_utc",
                table: "leads",
                columns: new[] { "tenant_id", "status", "next_follow_up_at_utc" });

            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("lead_sources"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("leads"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("follow_ups"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("demo_sessions"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("admission_checklist_templates"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("admissions"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("admission_documents"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("admission_reviews"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("file_scan_results"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("file_scan_results"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("admission_reviews"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("admission_documents"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("admissions"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("admission_checklist_templates"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("demo_sessions"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("follow_ups"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("leads"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("lead_sources"));
            migrationBuilder.DropTable(
                name: "admission_checklist_templates");

            migrationBuilder.DropTable(
                name: "admission_documents");

            migrationBuilder.DropTable(
                name: "admission_reviews");

            migrationBuilder.DropTable(
                name: "demo_sessions");

            migrationBuilder.DropTable(
                name: "file_scan_results");

            migrationBuilder.DropTable(
                name: "follow_ups");

            migrationBuilder.DropTable(
                name: "admissions");

            migrationBuilder.DropTable(
                name: "leads");

            migrationBuilder.DropTable(
                name: "lead_sources");
        }
    }
}
