#pragma warning disable CA1861
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCare.Modules.Learning.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialLearning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "assignments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lms_course_id = table.Column<Guid>(type: "uuid", nullable: true),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    instructions = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    max_marks = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    due_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_assignments", x => x.id);
                    table.UniqueConstraint("ak_assignments_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "coaching_batch_profiles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    academic_batch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    batch_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    batch_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    max_capacity = table.Column<int>(type: "integer", nullable: false),
                    enrolled_count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_coaching_batch_profiles", x => x.id);
                    table.UniqueConstraint("ak_coaching_batch_profiles_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "doubt_tickets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_topic = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    question_text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    mentor_answer = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    assigned_mentor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    answered_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_doubt_tickets", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "lms_courses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    target_program = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    is_published = table.Column<bool>(type: "boolean", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lms_courses", x => x.id);
                    table.UniqueConstraint("ak_lms_courses_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "ptm_bookings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    teacher_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    guardian_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    slot_start_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    duration_minutes = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ptm_bookings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "school_activities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    school_house_id = table.Column<Guid>(type: "uuid", nullable: true),
                    title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    scheduled_date = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_school_activities", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "school_diary_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_class_section = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    entry_date = table.Column<DateOnly>(type: "date", nullable: false),
                    summary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    author_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_school_diary_entries", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "school_houses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    color_hex = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    points = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_school_houses", x => x.id);
                    table.UniqueConstraint("ak_school_houses_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "student_certificates",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    certificate_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    certificate_number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    issued_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    issued_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_certificates", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "student_promotion_records",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_session_class = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    to_session_class = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    outcome = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    decided_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    decided_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_promotion_records", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "assignment_submissions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    assignment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    text_response = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    attachment_object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    marks_awarded = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    feedback = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    submitted_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    graded_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    graded_by_user_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_assignment_submissions", x => x.id);
                    table.ForeignKey(
                        name: "fk_assignment_submissions_assignments_tenant_id_assignment_id",
                        columns: x => new { x.tenant_id, x.assignment_id },
                        principalTable: "assignments",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "batch_transfer_records",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_batch_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    to_batch_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    approved_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    transferred_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_batch_transfer_records", x => x.id);
                    table.ForeignKey(
                        name: "fk_batch_transfer_records_coaching_batch_profiles_tenant_id_fr",
                        columns: x => new { x.tenant_id, x.from_batch_profile_id },
                        principalTable: "coaching_batch_profiles",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_batch_transfer_records_coaching_batch_profiles_tenant_id_to",
                        columns: x => new { x.tenant_id, x.to_batch_profile_id },
                        principalTable: "coaching_batch_profiles",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "trial_class_bookings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coaching_batch_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                    prospect_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    scheduled_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trial_class_bookings", x => x.id);
                    table.ForeignKey(
                        name: "fk_trial_class_bookings_coaching_batch_profiles_tenant_id_coac",
                        columns: x => new { x.tenant_id, x.coaching_batch_profile_id },
                        principalTable: "coaching_batch_profiles",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "lms_modules",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lms_course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lms_modules", x => x.id);
                    table.UniqueConstraint("ak_lms_modules_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_lms_modules_lms_courses_tenant_id_lms_course_id",
                        columns: x => new { x.tenant_id, x.lms_course_id },
                        principalTable: "lms_courses",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "lms_lessons",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lms_module_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    content_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    content_body = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    approved_video_url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    material_object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    duration_minutes = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lms_lessons", x => x.id);
                    table.UniqueConstraint("ak_lms_lessons_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_lms_lessons_lms_modules_tenant_id_lms_module_id",
                        columns: x => new { x.tenant_id, x.lms_module_id },
                        principalTable: "lms_modules",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "lesson_completions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lms_lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lesson_completions", x => x.id);
                    table.ForeignKey(
                        name: "fk_lesson_completions_lms_lessons_tenant_id_lms_lesson_id",
                        columns: x => new { x.tenant_id, x.lms_lesson_id },
                        principalTable: "lms_lessons",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_assignment_submissions_tenant_id_assignment_id_student_id",
                table: "assignment_submissions",
                columns: new[] { "tenant_id", "assignment_id", "student_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_assignments_tenant_id_due_at_utc",
                table: "assignments",
                columns: new[] { "tenant_id", "due_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_batch_transfer_records_tenant_id_from_batch_profile_id",
                table: "batch_transfer_records",
                columns: new[] { "tenant_id", "from_batch_profile_id" });

            migrationBuilder.CreateIndex(
                name: "ix_batch_transfer_records_tenant_id_to_batch_profile_id",
                table: "batch_transfer_records",
                columns: new[] { "tenant_id", "to_batch_profile_id" });

            migrationBuilder.CreateIndex(
                name: "ix_coaching_batch_profiles_tenant_id_batch_code",
                table: "coaching_batch_profiles",
                columns: new[] { "tenant_id", "batch_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_doubt_tickets_tenant_id_status_created_at_utc",
                table: "doubt_tickets",
                columns: new[] { "tenant_id", "status", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_lesson_completions_tenant_id_lms_lesson_id_student_id",
                table: "lesson_completions",
                columns: new[] { "tenant_id", "lms_lesson_id", "student_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_lms_courses_tenant_id_code",
                table: "lms_courses",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_lms_lessons_tenant_id_lms_module_id",
                table: "lms_lessons",
                columns: new[] { "tenant_id", "lms_module_id" });

            migrationBuilder.CreateIndex(
                name: "ix_lms_modules_tenant_id_lms_course_id",
                table: "lms_modules",
                columns: new[] { "tenant_id", "lms_course_id" });

            migrationBuilder.CreateIndex(
                name: "ix_ptm_bookings_tenant_id_teacher_user_id_slot_start_utc",
                table: "ptm_bookings",
                columns: new[] { "tenant_id", "teacher_user_id", "slot_start_utc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_school_diary_entries_tenant_id_entry_date",
                table: "school_diary_entries",
                columns: new[] { "tenant_id", "entry_date" });

            migrationBuilder.CreateIndex(
                name: "ix_school_houses_tenant_id_name",
                table: "school_houses",
                columns: new[] { "tenant_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_student_certificates_tenant_id_certificate_number",
                table: "student_certificates",
                columns: new[] { "tenant_id", "certificate_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_student_promotion_records_tenant_id_student_id_decided_at_u",
                table: "student_promotion_records",
                columns: new[] { "tenant_id", "student_id", "decided_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_trial_class_bookings_tenant_id_coaching_batch_profile_id",
                table: "trial_class_bookings",
                columns: new[] { "tenant_id", "coaching_batch_profile_id" });
            // SEC-TEN-002: Enforce PostgreSQL ENABLE + FORCE RLS
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("lms_courses"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("lms_modules"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("lms_lessons"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("lesson_completions"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("assignments"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("assignment_submissions"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("doubt_tickets"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("coaching_batch_profiles"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("trial_class_bookings"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("batch_transfer_records"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("school_houses"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("school_activities"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("school_diary_entries"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("ptm_bookings"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("student_certificates"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("student_promotion_records"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("lms_courses"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("lms_modules"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("lms_lessons"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("lesson_completions"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("assignments"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("assignment_submissions"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("doubt_tickets"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("coaching_batch_profiles"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("trial_class_bookings"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("batch_transfer_records"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("school_houses"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("school_activities"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("school_diary_entries"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("ptm_bookings"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("student_certificates"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("student_promotion_records"));

            migrationBuilder.DropTable(
                name: "assignment_submissions");

            migrationBuilder.DropTable(
                name: "batch_transfer_records");

            migrationBuilder.DropTable(
                name: "doubt_tickets");

            migrationBuilder.DropTable(
                name: "lesson_completions");

            migrationBuilder.DropTable(
                name: "ptm_bookings");

            migrationBuilder.DropTable(
                name: "school_activities");

            migrationBuilder.DropTable(
                name: "school_diary_entries");

            migrationBuilder.DropTable(
                name: "school_houses");

            migrationBuilder.DropTable(
                name: "student_certificates");

            migrationBuilder.DropTable(
                name: "student_promotion_records");

            migrationBuilder.DropTable(
                name: "trial_class_bookings");

            migrationBuilder.DropTable(
                name: "assignments");

            migrationBuilder.DropTable(
                name: "lms_lessons");

            migrationBuilder.DropTable(
                name: "coaching_batch_profiles");

            migrationBuilder.DropTable(
                name: "lms_modules");

            migrationBuilder.DropTable(
                name: "lms_courses");
        }
    }
}

