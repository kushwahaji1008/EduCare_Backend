using System;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Academics.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AcademicServiceEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_timetable_periods_tenant_id_branch_id_sort_order",
                table: "timetable_periods");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "timetable_periods",
                type: "timestamptz",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "timetable_periods",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "timetable_periods",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_break",
                table: "timetable_periods",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "timetable_periods",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "timetable_entries",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "period_id",
                table: "timetable_entries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "timetable_entries",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "academic_session_id",
                table: "teacher_assignments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                table: "teacher_assignments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "teacher_assignments",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "teacher_assignments",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "weekly_periods",
                table: "teacher_assignments",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "subjects",
                type: "timestamptz",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "subjects",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "subjects",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "subject_type",
                table: "subjects",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Core");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "subjects",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "class_teacher_employee_id",
                table: "sections",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "sections",
                type: "timestamptz",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "sections",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "sections",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<Guid>(
                name: "room_id",
                table: "sections",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "sections",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "rooms",
                type: "timestamptz",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "rooms",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "room_type",
                table: "rooms",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Classroom");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "rooms",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "courses",
                type: "timestamptz",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "courses",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "duration_weeks",
                table: "courses",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "courses",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "courses",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "classes",
                type: "timestamptz",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "classes",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "classes",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "classes",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "batches",
                type: "timestamptz",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "batches",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "enrolled_count",
                table: "batches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "room_id",
                table: "batches",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "batches",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Active");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "batches",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "academic_sessions",
                type: "timestamptz",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "academic_sessions",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "academic_sessions",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Planned");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "academic_sessions",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "ak_timetable_periods_tenant_id",
                table: "timetable_periods",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.AddUniqueConstraint(
                name: "ak_timetable_entries_tenant_id",
                table: "timetable_entries",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.CreateTable(
                name: "substitute_assignments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    academic_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    timetable_entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                    substitution_date = table.Column<DateOnly>(type: "date", nullable: false),
                    period_id = table.Column<Guid>(type: "uuid", nullable: true),
                    start_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    end_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    absent_teacher_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    substitute_teacher_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    section_id = table.Column<Guid>(type: "uuid", nullable: true),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    assigned_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_by = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_substitute_assignments", x => x.id);
                    table.CheckConstraint("ck_substitute_assignments_time_range", "end_time > start_time");
                    table.ForeignKey(
                        name: "fk_substitute_assignments_academic_sessions_tenant_id_academic",
                        columns: x => new { x.tenant_id, x.academic_session_id },
                        principalTable: "academic_sessions",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_substitute_assignments_subjects_tenant_id_subject_id",
                        columns: x => new { x.tenant_id, x.subject_id },
                        principalTable: "subjects",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_substitute_assignments_timetable_entries_tenant_id_timetabl",
                        columns: x => new { x.tenant_id, x.timetable_entry_id },
                        principalTable: "timetable_entries",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "syllabus_units",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    academic_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    scope_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_number = table.Column<int>(type: "integer", nullable: false),
                    unit_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    completion_percentage = table.Column<int>(type: "integer", nullable: false),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_by = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_syllabus_units", x => x.id);
                    table.CheckConstraint("ck_syllabus_units_completion_bounds", "completion_percentage >= 0 AND completion_percentage <= 100");
                    table.CheckConstraint("ck_syllabus_units_unit_number_positive", "unit_number > 0");
                    table.ForeignKey(
                        name: "fk_syllabus_units_academic_sessions_tenant_id_academic_session",
                        columns: x => new { x.tenant_id, x.academic_session_id },
                        principalTable: "academic_sessions",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_syllabus_units_subjects_tenant_id_subject_id",
                        columns: x => new { x.tenant_id, x.subject_id },
                        principalTable: "subjects",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_timetable_periods_tenant_id_branch_id_sort_order",
                table: "timetable_periods",
                columns: new[] { "tenant_id", "branch_id", "sort_order" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_timetable_periods_time_range",
                table: "timetable_periods",
                sql: "end_time > start_time");

            migrationBuilder.CreateIndex(
                name: "ix_timetable_entries_tenant_id_batch_id",
                table: "timetable_entries",
                columns: new[] { "tenant_id", "batch_id" });

            migrationBuilder.CreateIndex(
                name: "ix_timetable_entries_tenant_id_branch_id_batch_id_status",
                table: "timetable_entries",
                columns: new[] { "tenant_id", "branch_id", "batch_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_timetable_entries_tenant_id_branch_id_section_id_status",
                table: "timetable_entries",
                columns: new[] { "tenant_id", "branch_id", "section_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_timetable_entries_tenant_id_period_id",
                table: "timetable_entries",
                columns: new[] { "tenant_id", "period_id" });

            migrationBuilder.CreateIndex(
                name: "ix_timetable_entries_tenant_id_section_id",
                table: "timetable_entries",
                columns: new[] { "tenant_id", "section_id" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_timetable_entries_scope_xor",
                table: "timetable_entries",
                sql: "(section_id IS NULL) OR (batch_id IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_timetable_entries_time_range",
                table: "timetable_entries",
                sql: "end_time > start_time");

            migrationBuilder.CreateIndex(
                name: "ix_teacher_assignments_tenant_id_academic_session_id",
                table: "teacher_assignments",
                columns: new[] { "tenant_id", "academic_session_id" });

            migrationBuilder.CreateIndex(
                name: "ix_teacher_assignments_tenant_id_branch_id_academic_session_id",
                table: "teacher_assignments",
                columns: new[] { "tenant_id", "branch_id", "academic_session_id" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_teacher_assignments_scope_xor",
                table: "teacher_assignments",
                sql: "(section_id IS NULL) <> (batch_id IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_teacher_assignments_weekly_periods",
                table: "teacher_assignments",
                sql: "weekly_periods >= 0 AND weekly_periods <= 60");

            migrationBuilder.CreateIndex(
                name: "ix_subjects_tenant_id_subject_type_is_active",
                table: "subjects",
                columns: new[] { "tenant_id", "subject_type", "is_active" });

            migrationBuilder.CreateIndex(
                name: "ix_sections_tenant_id_room_id",
                table: "sections",
                columns: new[] { "tenant_id", "room_id" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_sections_capacity_positive",
                table: "sections",
                sql: "capacity > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_rooms_capacity_positive",
                table: "rooms",
                sql: "capacity > 0");

            migrationBuilder.CreateIndex(
                name: "ix_courses_tenant_id_branch_id_is_active",
                table: "courses",
                columns: new[] { "tenant_id", "branch_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "ix_classes_tenant_id_branch_id_is_active",
                table: "classes",
                columns: new[] { "tenant_id", "branch_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "ix_batches_tenant_id_room_id",
                table: "batches",
                columns: new[] { "tenant_id", "room_id" });

            migrationBuilder.CreateIndex(
                name: "ix_batches_tenant_id_status_is_active",
                table: "batches",
                columns: new[] { "tenant_id", "status", "is_active" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_batches_capacity_bounds",
                table: "batches",
                sql: "capacity > 0 AND enrolled_count >= 0 AND enrolled_count <= capacity");

            migrationBuilder.AddCheckConstraint(
                name: "ck_batches_dates",
                table: "batches",
                sql: "end_date IS NULL OR end_date > start_date");

            migrationBuilder.CreateIndex(
                name: "ix_academic_sessions_one_active_per_tenant",
                table: "academic_sessions",
                column: "tenant_id",
                unique: true,
                filter: "is_current = true");

            migrationBuilder.AddCheckConstraint(
                name: "ck_academic_sessions_dates",
                table: "academic_sessions",
                sql: "end_date > start_date");

            migrationBuilder.CreateIndex(
                name: "ix_substitute_assignments_tenant_id_academic_session_id",
                table: "substitute_assignments",
                columns: new[] { "tenant_id", "academic_session_id" });

            migrationBuilder.CreateIndex(
                name: "ix_substitute_assignments_tenant_id_subject_id",
                table: "substitute_assignments",
                columns: new[] { "tenant_id", "subject_id" });

            migrationBuilder.CreateIndex(
                name: "ix_substitute_assignments_tenant_id_substitution_date_substitu",
                table: "substitute_assignments",
                columns: new[] { "tenant_id", "substitution_date", "substitute_teacher_employee_id" });

            migrationBuilder.CreateIndex(
                name: "ix_substitute_assignments_tenant_id_timetable_entry_id_substit",
                table: "substitute_assignments",
                columns: new[] { "tenant_id", "timetable_entry_id", "substitution_date" });

            migrationBuilder.CreateIndex(
                name: "ix_syllabus_units_tenant_id_academic_session_id",
                table: "syllabus_units",
                columns: new[] { "tenant_id", "academic_session_id" });

            migrationBuilder.CreateIndex(
                name: "ix_syllabus_units_tenant_id_scope_type_scope_id",
                table: "syllabus_units",
                columns: new[] { "tenant_id", "scope_type", "scope_id" });

            migrationBuilder.CreateIndex(
                name: "ix_syllabus_units_tenant_id_subject_id_scope_type_scope_id_uni",
                table: "syllabus_units",
                columns: new[] { "tenant_id", "subject_id", "scope_type", "scope_id", "unit_number" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_batches_rooms_tenant_id_room_id",
                table: "batches",
                columns: new[] { "tenant_id", "room_id" },
                principalTable: "rooms",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_sections_rooms_tenant_id_room_id",
                table: "sections",
                columns: new[] { "tenant_id", "room_id" },
                principalTable: "rooms",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_teacher_assignments_academic_sessions_tenant_id_academic_se",
                table: "teacher_assignments",
                columns: new[] { "tenant_id", "academic_session_id" },
                principalTable: "academic_sessions",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_timetable_entries_batches_tenant_id_batch_id",
                table: "timetable_entries",
                columns: new[] { "tenant_id", "batch_id" },
                principalTable: "batches",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_timetable_entries_sections_tenant_id_section_id",
                table: "timetable_entries",
                columns: new[] { "tenant_id", "section_id" },
                principalTable: "sections",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_timetable_entries_timetable_periods_tenant_id_period_id",
                table: "timetable_entries",
                columns: new[] { "tenant_id", "period_id" },
                principalTable: "timetable_periods",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("UPDATE academic_sessions SET status = CASE WHEN is_current THEN 'Active' ELSE 'Planned' END WHERE status = '' OR status IS NULL;");
            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX IF NOT EXISTS ix_teacher_assignments_unique_scope
                    ON public.teacher_assignments (
                        tenant_id,
                        COALESCE(academic_session_id, '00000000-0000-0000-0000-000000000000'::uuid),
                        teacher_employee_id,
                        subject_id,
                        COALESCE(section_id, '00000000-0000-0000-0000-000000000000'::uuid),
                        COALESCE(batch_id, '00000000-0000-0000-0000-000000000000'::uuid));
                """);
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("substitute_assignments"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("syllabus_units"));
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON public.substitute_assignments, public.syllabus_units TO educare_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS public.ix_teacher_assignments_unique_scope;");
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("syllabus_units"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("substitute_assignments"));
            migrationBuilder.DropForeignKey(
                name: "fk_batches_rooms_tenant_id_room_id",
                table: "batches");

            migrationBuilder.DropForeignKey(
                name: "fk_sections_rooms_tenant_id_room_id",
                table: "sections");

            migrationBuilder.DropForeignKey(
                name: "fk_teacher_assignments_academic_sessions_tenant_id_academic_se",
                table: "teacher_assignments");

            migrationBuilder.DropForeignKey(
                name: "fk_timetable_entries_batches_tenant_id_batch_id",
                table: "timetable_entries");

            migrationBuilder.DropForeignKey(
                name: "fk_timetable_entries_sections_tenant_id_section_id",
                table: "timetable_entries");

            migrationBuilder.DropForeignKey(
                name: "fk_timetable_entries_timetable_periods_tenant_id_period_id",
                table: "timetable_entries");

            migrationBuilder.DropTable(
                name: "substitute_assignments");

            migrationBuilder.DropTable(
                name: "syllabus_units");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_timetable_periods_tenant_id",
                table: "timetable_periods");

            migrationBuilder.DropIndex(
                name: "ix_timetable_periods_tenant_id_branch_id_sort_order",
                table: "timetable_periods");

            migrationBuilder.DropCheckConstraint(
                name: "ck_timetable_periods_time_range",
                table: "timetable_periods");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_timetable_entries_tenant_id",
                table: "timetable_entries");

            migrationBuilder.DropIndex(
                name: "ix_timetable_entries_tenant_id_batch_id",
                table: "timetable_entries");

            migrationBuilder.DropIndex(
                name: "ix_timetable_entries_tenant_id_branch_id_batch_id_status",
                table: "timetable_entries");

            migrationBuilder.DropIndex(
                name: "ix_timetable_entries_tenant_id_branch_id_section_id_status",
                table: "timetable_entries");

            migrationBuilder.DropIndex(
                name: "ix_timetable_entries_tenant_id_period_id",
                table: "timetable_entries");

            migrationBuilder.DropIndex(
                name: "ix_timetable_entries_tenant_id_section_id",
                table: "timetable_entries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_timetable_entries_scope_xor",
                table: "timetable_entries");

            migrationBuilder.DropCheckConstraint(
                name: "ck_timetable_entries_time_range",
                table: "timetable_entries");

            migrationBuilder.DropIndex(
                name: "ix_teacher_assignments_tenant_id_academic_session_id",
                table: "teacher_assignments");

            migrationBuilder.DropIndex(
                name: "ix_teacher_assignments_tenant_id_branch_id_academic_session_id",
                table: "teacher_assignments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_teacher_assignments_scope_xor",
                table: "teacher_assignments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_teacher_assignments_weekly_periods",
                table: "teacher_assignments");

            migrationBuilder.DropIndex(
                name: "ix_subjects_tenant_id_subject_type_is_active",
                table: "subjects");

            migrationBuilder.DropIndex(
                name: "ix_sections_tenant_id_room_id",
                table: "sections");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sections_capacity_positive",
                table: "sections");

            migrationBuilder.DropCheckConstraint(
                name: "ck_rooms_capacity_positive",
                table: "rooms");

            migrationBuilder.DropIndex(
                name: "ix_courses_tenant_id_branch_id_is_active",
                table: "courses");

            migrationBuilder.DropIndex(
                name: "ix_classes_tenant_id_branch_id_is_active",
                table: "classes");

            migrationBuilder.DropIndex(
                name: "ix_batches_tenant_id_room_id",
                table: "batches");

            migrationBuilder.DropIndex(
                name: "ix_batches_tenant_id_status_is_active",
                table: "batches");

            migrationBuilder.DropCheckConstraint(
                name: "ck_batches_capacity_bounds",
                table: "batches");

            migrationBuilder.DropCheckConstraint(
                name: "ck_batches_dates",
                table: "batches");

            migrationBuilder.DropIndex(
                name: "ix_academic_sessions_one_active_per_tenant",
                table: "academic_sessions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_academic_sessions_dates",
                table: "academic_sessions");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "timetable_periods");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "timetable_periods");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "timetable_periods");

            migrationBuilder.DropColumn(
                name: "is_break",
                table: "timetable_periods");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "timetable_periods");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "timetable_entries");

            migrationBuilder.DropColumn(
                name: "period_id",
                table: "timetable_entries");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "timetable_entries");

            migrationBuilder.DropColumn(
                name: "academic_session_id",
                table: "teacher_assignments");

            migrationBuilder.DropColumn(
                name: "branch_id",
                table: "teacher_assignments");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "teacher_assignments");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "teacher_assignments");

            migrationBuilder.DropColumn(
                name: "weekly_periods",
                table: "teacher_assignments");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "subjects");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "subjects");

            migrationBuilder.DropColumn(
                name: "description",
                table: "subjects");

            migrationBuilder.DropColumn(
                name: "subject_type",
                table: "subjects");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "subjects");

            migrationBuilder.DropColumn(
                name: "class_teacher_employee_id",
                table: "sections");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "sections");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "sections");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "sections");

            migrationBuilder.DropColumn(
                name: "room_id",
                table: "sections");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "sections");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "rooms");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "rooms");

            migrationBuilder.DropColumn(
                name: "room_type",
                table: "rooms");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "rooms");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "duration_weeks",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "classes");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "classes");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "classes");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "classes");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "batches");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "batches");

            migrationBuilder.DropColumn(
                name: "enrolled_count",
                table: "batches");

            migrationBuilder.DropColumn(
                name: "room_id",
                table: "batches");

            migrationBuilder.DropColumn(
                name: "status",
                table: "batches");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "batches");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "academic_sessions");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "academic_sessions");

            migrationBuilder.DropColumn(
                name: "status",
                table: "academic_sessions");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "academic_sessions");

            migrationBuilder.CreateIndex(
                name: "ix_timetable_periods_tenant_id_branch_id_sort_order",
                table: "timetable_periods",
                columns: new[] { "tenant_id", "branch_id", "sort_order" });
        }
    }
}
