using System;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Learning.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LearningServiceEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "lms_modules",
                type: "timestamptz",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "lms_modules",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "system");

            migrationBuilder.AddColumn<bool>(
                name: "is_published",
                table: "lms_modules",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "lms_modules",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "lms_lessons",
                type: "timestamptz",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "lms_lessons",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "system");

            migrationBuilder.AddColumn<bool>(
                name: "is_published",
                table: "lms_lessons",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "lms_lessons",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "academic_session_id",
                table: "lms_courses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                table: "lms_courses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "cover_image_object_key",
                table: "lms_courses",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "lms_courses",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "system");

            migrationBuilder.AddColumn<Guid>(
                name: "scope_id",
                table: "lms_courses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "scope_type",
                table: "lms_courses",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "lms_courses",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Draft");

            migrationBuilder.AddColumn<Guid>(
                name: "subject_id",
                table: "lms_courses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "lms_courses",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "doubt_tickets",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "system");

            migrationBuilder.AddColumn<Guid>(
                name: "lms_lesson_id",
                table: "doubt_tickets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "resolved_at_utc",
                table: "doubt_tickets",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "subject_id",
                table: "doubt_tickets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "title",
                table: "doubt_tickets",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "doubt_tickets",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "allow_late_submission",
                table: "assignments",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "attachment_object_key",
                table: "assignments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "assignments",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "system");

            migrationBuilder.AddColumn<Guid>(
                name: "scope_id",
                table: "assignments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "scope_type",
                table: "assignments",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "assignments",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Published");

            migrationBuilder.AddColumn<Guid>(
                name: "subject_id",
                table: "assignments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "assignments",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_late",
                table: "assignment_submissions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "previous_submission_json",
                table: "assignment_submissions",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "assignment_submissions",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "version_number",
                table: "assignment_submissions",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddUniqueConstraint(
                name: "ak_doubt_tickets_tenant_id",
                table: "doubt_tickets",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.CreateTable(
                name: "doubt_messages",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    doubt_ticket_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sender_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sender_role = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    message_text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    attachment_object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    created_by = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_doubt_messages", x => x.id);
                    table.ForeignKey(
                        name: "fk_doubt_messages_doubt_tickets_tenant_id_doubt_ticket_id",
                        columns: x => new { x.tenant_id, x.doubt_ticket_id },
                        principalTable: "doubt_tickets",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_lms_courses_tenant_id_status_is_published",
                table: "lms_courses",
                columns: new[] { "tenant_id", "status", "is_published" });

            migrationBuilder.CreateIndex(
                name: "ix_assignments_tenant_id_status",
                table: "assignments",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_doubt_messages_tenant_id_doubt_ticket_id_created_at_utc",
                table: "doubt_messages",
                columns: new[] { "tenant_id", "doubt_ticket_id", "created_at_utc" });

            migrationBuilder.Sql("""
                UPDATE public.lms_courses
                SET status = 'Published'
                WHERE is_published = true AND status = 'Draft';
                UPDATE public.doubt_tickets
                SET title = left(question_text, 120)
                WHERE title = '';
                """);
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("doubt_messages"));
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON public.doubt_messages TO educare_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("doubt_messages"));
            migrationBuilder.DropTable(
                name: "doubt_messages");

            migrationBuilder.DropIndex(
                name: "ix_lms_courses_tenant_id_status_is_published",
                table: "lms_courses");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_doubt_tickets_tenant_id",
                table: "doubt_tickets");

            migrationBuilder.DropIndex(
                name: "ix_assignments_tenant_id_status",
                table: "assignments");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "lms_modules");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "lms_modules");

            migrationBuilder.DropColumn(
                name: "is_published",
                table: "lms_modules");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "lms_modules");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "lms_lessons");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "lms_lessons");

            migrationBuilder.DropColumn(
                name: "is_published",
                table: "lms_lessons");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "lms_lessons");

            migrationBuilder.DropColumn(
                name: "academic_session_id",
                table: "lms_courses");

            migrationBuilder.DropColumn(
                name: "branch_id",
                table: "lms_courses");

            migrationBuilder.DropColumn(
                name: "cover_image_object_key",
                table: "lms_courses");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "lms_courses");

            migrationBuilder.DropColumn(
                name: "scope_id",
                table: "lms_courses");

            migrationBuilder.DropColumn(
                name: "scope_type",
                table: "lms_courses");

            migrationBuilder.DropColumn(
                name: "status",
                table: "lms_courses");

            migrationBuilder.DropColumn(
                name: "subject_id",
                table: "lms_courses");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "lms_courses");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "doubt_tickets");

            migrationBuilder.DropColumn(
                name: "lms_lesson_id",
                table: "doubt_tickets");

            migrationBuilder.DropColumn(
                name: "resolved_at_utc",
                table: "doubt_tickets");

            migrationBuilder.DropColumn(
                name: "subject_id",
                table: "doubt_tickets");

            migrationBuilder.DropColumn(
                name: "title",
                table: "doubt_tickets");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "doubt_tickets");

            migrationBuilder.DropColumn(
                name: "allow_late_submission",
                table: "assignments");

            migrationBuilder.DropColumn(
                name: "attachment_object_key",
                table: "assignments");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "assignments");

            migrationBuilder.DropColumn(
                name: "scope_id",
                table: "assignments");

            migrationBuilder.DropColumn(
                name: "scope_type",
                table: "assignments");

            migrationBuilder.DropColumn(
                name: "status",
                table: "assignments");

            migrationBuilder.DropColumn(
                name: "subject_id",
                table: "assignments");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "assignments");

            migrationBuilder.DropColumn(
                name: "is_late",
                table: "assignment_submissions");

            migrationBuilder.DropColumn(
                name: "previous_submission_json",
                table: "assignment_submissions");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "assignment_submissions");

            migrationBuilder.DropColumn(
                name: "version_number",
                table: "assignment_submissions");
        }
    }
}
