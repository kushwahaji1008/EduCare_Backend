using System;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Exam.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExamServiceEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_question_bank_items_tenant_id_subject_code_topic_difficulty",
                table: "question_bank_items");

            migrationBuilder.AddColumn<string>(
                name: "decision_notes",
                table: "result_reevaluation_requests",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "exam_id",
                table: "result_reevaluation_requests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "result_reevaluation_requests",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "attachment_object_key",
                table: "question_bank_items",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "correct_answer_json",
                table: "question_bank_items",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "question_bank_items",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "question_bank_items",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<Guid>(
                name: "subject_id",
                table: "question_bank_items",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "question_bank_items",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "grading_scales",
                type: "timestamptz",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "grading_scales",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "grading_scales",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "grading_scales",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "academic_session_id",
                table: "exams",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "exams",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "mode",
                table: "exams",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Offline");

            migrationBuilder.AddColumn<Guid>(
                name: "scope_id",
                table: "exams",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "scope_type",
                table: "exams",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "exams",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "answer_key_json",
                table: "exam_subjects",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "exam_subjects",
                type: "timestamptz",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "exam_subjects",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "negative_marks_per_wrong",
                table: "exam_subjects",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<decimal>(
                name: "positive_marks_per_correct",
                table: "exam_subjects",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 4m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "exam_subjects",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "exam_results_summary",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    total_obtained = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    total_max = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    percentage = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    overall_grade = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    grade_point = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    is_pass = table.Column<bool>(type: "boolean", nullable: false),
                    is_absent = table.Column<bool>(type: "boolean", nullable: false),
                    rank = table.Column<int>(type: "integer", nullable: false),
                    percentile = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    report_card_object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    computed_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_by = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exam_results_summary", x => x.id);
                    table.ForeignKey(
                        name: "fk_exam_results_summary_exams_tenant_id_exam_id",
                        columns: x => new { x.tenant_id, x.exam_id },
                        principalTable: "exams",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "omr_import_batches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    total_sheets = table.Column<int>(type: "integer", nullable: false),
                    valid_sheets = table.Column<int>(type: "integer", nullable: false),
                    unmatched_count = table.Column<int>(type: "integer", nullable: false),
                    conflict_count = table.Column<int>(type: "integer", nullable: false),
                    error_summary_json = table.Column<string>(type: "jsonb", nullable: true),
                    imported_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_by = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_omr_import_batches", x => x.id);
                    table.ForeignKey(
                        name: "fk_omr_import_batches_exams_tenant_id_exam_id",
                        columns: x => new { x.tenant_id, x.exam_id },
                        principalTable: "exams",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_result_reevaluation_requests_tenant_id_exam_id_status",
                table: "result_reevaluation_requests",
                columns: new[] { "tenant_id", "exam_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_question_bank_items_tenant_id_subject_code_topic_difficulty",
                table: "question_bank_items",
                columns: new[] { "tenant_id", "subject_code", "topic", "difficulty", "question_type" });

            migrationBuilder.CreateIndex(
                name: "ix_grading_scales_one_default_per_tenant",
                table: "grading_scales",
                column: "tenant_id",
                unique: true,
                filter: "is_default = true");

            migrationBuilder.CreateIndex(
                name: "ix_exams_tenant_id_branch_id_status",
                table: "exams",
                columns: new[] { "tenant_id", "branch_id", "status" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_exam_subjects_marks_bounds",
                table: "exam_subjects",
                sql: "max_marks > 0 AND pass_marks >= 0 AND pass_marks <= max_marks");

            migrationBuilder.CreateIndex(
                name: "ix_exam_marks_tenant_id_exam_id_student_id",
                table: "exam_marks",
                columns: new[] { "tenant_id", "exam_id", "student_id" });

            migrationBuilder.CreateIndex(
                name: "ix_exam_results_summary_tenant_id_exam_id_rank",
                table: "exam_results_summary",
                columns: new[] { "tenant_id", "exam_id", "rank" });

            migrationBuilder.CreateIndex(
                name: "ix_exam_results_summary_tenant_id_exam_id_student_id",
                table: "exam_results_summary",
                columns: new[] { "tenant_id", "exam_id", "student_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_omr_import_batches_tenant_id_exam_id_created_at_utc",
                table: "omr_import_batches",
                columns: new[] { "tenant_id", "exam_id", "created_at_utc" });

            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("exam_results_summary"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("omr_import_batches"));
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON public.exam_results_summary, public.omr_import_batches TO educare_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("omr_import_batches"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("exam_results_summary"));
            migrationBuilder.DropTable(
                name: "exam_results_summary");

            migrationBuilder.DropTable(
                name: "omr_import_batches");

            migrationBuilder.DropIndex(
                name: "ix_result_reevaluation_requests_tenant_id_exam_id_status",
                table: "result_reevaluation_requests");

            migrationBuilder.DropIndex(
                name: "ix_question_bank_items_tenant_id_subject_code_topic_difficulty",
                table: "question_bank_items");

            migrationBuilder.DropIndex(
                name: "ix_grading_scales_one_default_per_tenant",
                table: "grading_scales");

            migrationBuilder.DropIndex(
                name: "ix_exams_tenant_id_branch_id_status",
                table: "exams");

            migrationBuilder.DropCheckConstraint(
                name: "ck_exam_subjects_marks_bounds",
                table: "exam_subjects");

            migrationBuilder.DropIndex(
                name: "ix_exam_marks_tenant_id_exam_id_student_id",
                table: "exam_marks");

            migrationBuilder.DropColumn(
                name: "decision_notes",
                table: "result_reevaluation_requests");

            migrationBuilder.DropColumn(
                name: "exam_id",
                table: "result_reevaluation_requests");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "result_reevaluation_requests");

            migrationBuilder.DropColumn(
                name: "attachment_object_key",
                table: "question_bank_items");

            migrationBuilder.DropColumn(
                name: "correct_answer_json",
                table: "question_bank_items");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "question_bank_items");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "question_bank_items");

            migrationBuilder.DropColumn(
                name: "subject_id",
                table: "question_bank_items");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "question_bank_items");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "grading_scales");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "grading_scales");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "grading_scales");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "grading_scales");

            migrationBuilder.DropColumn(
                name: "academic_session_id",
                table: "exams");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "exams");

            migrationBuilder.DropColumn(
                name: "mode",
                table: "exams");

            migrationBuilder.DropColumn(
                name: "scope_id",
                table: "exams");

            migrationBuilder.DropColumn(
                name: "scope_type",
                table: "exams");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "exams");

            migrationBuilder.DropColumn(
                name: "answer_key_json",
                table: "exam_subjects");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "exam_subjects");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "exam_subjects");

            migrationBuilder.DropColumn(
                name: "negative_marks_per_wrong",
                table: "exam_subjects");

            migrationBuilder.DropColumn(
                name: "positive_marks_per_correct",
                table: "exam_subjects");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "exam_subjects");

            migrationBuilder.CreateIndex(
                name: "ix_question_bank_items_tenant_id_subject_code_topic_difficulty",
                table: "question_bank_items",
                columns: new[] { "tenant_id", "subject_code", "topic", "difficulty" });
        }
    }
}
