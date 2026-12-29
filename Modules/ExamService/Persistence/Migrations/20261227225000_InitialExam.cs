#pragma warning disable CA1861
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCore.Modules.Exam.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialExam : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "exams",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    test_series_id = table.Column<Guid>(type: "uuid", nullable: true),
                    grading_scale_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    exam_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    academic_session_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    approved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    approved_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    published_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exams", x => x.id);
                    table.UniqueConstraint("ak_exams_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "grading_scales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grading_scales", x => x.id);
                    table.UniqueConstraint("ak_grading_scales_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "question_bank_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    topic = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    tags_csv = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    difficulty = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    question_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    prompt = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    options_json = table.Column<string>(type: "jsonb", nullable: true),
                    correct_answer_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    default_marks = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    negative_marks = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_question_bank_items", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "test_blueprints",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    subject_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    total_questions = table.Column<int>(type: "integer", nullable: false),
                    total_marks = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    rules_json = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_test_blueprints", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "test_series",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    target_course_or_batch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_test_series", x => x.id);
                    table.UniqueConstraint("ak_test_series_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "exam_roster_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    roll_number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exam_roster_entries", x => x.id);
                    table.ForeignKey(
                        name: "fk_exam_roster_entries_exams_tenant_id_exam_id",
                        columns: x => new { x.tenant_id, x.exam_id },
                        principalTable: "exams",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "exam_subjects",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    max_marks = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    pass_marks = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    scheduled_start_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    duration_minutes = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exam_subjects", x => x.id);
                    table.UniqueConstraint("ak_exam_subjects_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_exam_subjects_exams_tenant_id_exam_id",
                        columns: x => new { x.tenant_id, x.exam_id },
                        principalTable: "exams",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "online_test_attempts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    answers_json = table.Column<string>(type: "jsonb", nullable: false),
                    computed_score = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    started_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    submitted_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_online_test_attempts", x => x.id);
                    table.ForeignKey(
                        name: "fk_online_test_attempts_exams_tenant_id_exam_id",
                        columns: x => new { x.tenant_id, x.exam_id },
                        principalTable: "exams",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "grade_bands",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    grading_scale_id = table.Column<Guid>(type: "uuid", nullable: false),
                    grade_letter = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    min_percentage = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    max_percentage = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    grade_point = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    is_pass = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grade_bands", x => x.id);
                    table.ForeignKey(
                        name: "fk_grade_bands_grading_scales_tenant_id_grading_scale_id",
                        columns: x => new { x.tenant_id, x.grading_scale_id },
                        principalTable: "grading_scales",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "exam_marks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    marks_obtained = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    is_absent = table.Column<bool>(type: "boolean", nullable: false),
                    source = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    entered_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exam_marks", x => x.id);
                    table.UniqueConstraint("ak_exam_marks_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_exam_marks_exam_subjects_tenant_id_exam_subject_id",
                        columns: x => new { x.tenant_id, x.exam_subject_id },
                        principalTable: "exam_subjects",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "result_reevaluation_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_mark_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    previous_marks = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    revised_marks = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    requested_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reviewed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    requested_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    decided_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_result_reevaluation_requests", x => x.id);
                    table.ForeignKey(
                        name: "fk_result_reevaluation_requests_exam_marks_tenant_id_exam_mark",
                        columns: x => new { x.tenant_id, x.exam_mark_id },
                        principalTable: "exam_marks",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_exam_marks_tenant_id_exam_subject_id_student_id",
                table: "exam_marks",
                columns: new[] { "tenant_id", "exam_subject_id", "student_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_exam_roster_entries_tenant_id_exam_id_student_id",
                table: "exam_roster_entries",
                columns: new[] { "tenant_id", "exam_id", "student_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_exam_subjects_tenant_id_exam_id_subject_id",
                table: "exam_subjects",
                columns: new[] { "tenant_id", "exam_id", "subject_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_exams_tenant_id_code",
                table: "exams",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_grade_bands_tenant_id_grading_scale_id",
                table: "grade_bands",
                columns: new[] { "tenant_id", "grading_scale_id" });

            migrationBuilder.CreateIndex(
                name: "ix_grading_scales_tenant_id_code",
                table: "grading_scales",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_online_test_attempts_tenant_id_exam_id_student_id",
                table: "online_test_attempts",
                columns: new[] { "tenant_id", "exam_id", "student_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_question_bank_items_tenant_id_subject_code_topic_difficulty",
                table: "question_bank_items",
                columns: new[] { "tenant_id", "subject_code", "topic", "difficulty" });

            migrationBuilder.CreateIndex(
                name: "ix_result_reevaluation_requests_tenant_id_exam_mark_id",
                table: "result_reevaluation_requests",
                columns: new[] { "tenant_id", "exam_mark_id" });

            migrationBuilder.CreateIndex(
                name: "ix_test_series_tenant_id_code",
                table: "test_series",
                columns: new[] { "tenant_id", "code" },
                unique: true);
            // SEC-TEN-002: Enforce PostgreSQL ENABLE + FORCE RLS
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("grading_scales"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("grade_bands"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("test_series"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("exams"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("exam_subjects"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("exam_roster_entries"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("exam_marks"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("result_reevaluation_requests"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("question_bank_items"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("test_blueprints"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("online_test_attempts"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("grading_scales"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("grade_bands"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("test_series"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("exams"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("exam_subjects"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("exam_roster_entries"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("exam_marks"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("result_reevaluation_requests"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("question_bank_items"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("test_blueprints"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("online_test_attempts"));

            migrationBuilder.DropTable(
                name: "exam_roster_entries");

            migrationBuilder.DropTable(
                name: "grade_bands");

            migrationBuilder.DropTable(
                name: "online_test_attempts");

            migrationBuilder.DropTable(
                name: "question_bank_items");

            migrationBuilder.DropTable(
                name: "result_reevaluation_requests");

            migrationBuilder.DropTable(
                name: "test_blueprints");

            migrationBuilder.DropTable(
                name: "test_series");

            migrationBuilder.DropTable(
                name: "grading_scales");

            migrationBuilder.DropTable(
                name: "exam_marks");

            migrationBuilder.DropTable(
                name: "exam_subjects");

            migrationBuilder.DropTable(
                name: "exams");
        }
    }
}

