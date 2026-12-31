using System;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Academics.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialAcademics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "academic_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    structure_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    is_current = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_academic_sessions", x => x.id);
                    table.UniqueConstraint("ak_academic_sessions_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "rooms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    capacity = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rooms", x => x.id);
                    table.UniqueConstraint("ak_rooms_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "subjects",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_subjects", x => x.id);
                    table.UniqueConstraint("ak_subjects_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "timetable_periods",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    start_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    end_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_timetable_periods", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "classes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    academic_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_classes", x => x.id);
                    table.UniqueConstraint("ak_classes_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_classes_academic_sessions_tenant_id_academic_session_id",
                        columns: x => new { x.tenant_id, x.academic_session_id },
                        principalTable: "academic_sessions",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "courses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    academic_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_courses", x => x.id);
                    table.UniqueConstraint("ak_courses_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_courses_academic_sessions_tenant_id_academic_session_id",
                        columns: x => new { x.tenant_id, x.academic_session_id },
                        principalTable: "academic_sessions",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "timetable_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    academic_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    section_id = table.Column<Guid>(type: "uuid", nullable: true),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    teacher_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_one_time = table.Column<bool>(type: "boolean", nullable: false),
                    day_of_week = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    specific_date = table.Column<DateOnly>(type: "date", nullable: true),
                    start_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    end_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_timetable_entries", x => x.id);
                    table.ForeignKey(
                        name: "fk_timetable_entries_academic_sessions_tenant_id_academic_sess",
                        columns: x => new { x.tenant_id, x.academic_session_id },
                        principalTable: "academic_sessions",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_timetable_entries_rooms_tenant_id_room_id",
                        columns: x => new { x.tenant_id, x.room_id },
                        principalTable: "rooms",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_timetable_entries_subjects_tenant_id_subject_id",
                        columns: x => new { x.tenant_id, x.subject_id },
                        principalTable: "subjects",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "class_subjects",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    class_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_class_subjects", x => new { x.tenant_id, x.class_id, x.subject_id });
                    table.ForeignKey(
                        name: "fk_class_subjects_classes_tenant_id_class_id",
                        columns: x => new { x.tenant_id, x.class_id },
                        principalTable: "classes",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_class_subjects_subjects_tenant_id_subject_id",
                        columns: x => new { x.tenant_id, x.subject_id },
                        principalTable: "subjects",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sections",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    class_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    capacity = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sections", x => x.id);
                    table.UniqueConstraint("ak_sections_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_sections_classes_tenant_id_class_id",
                        columns: x => new { x.tenant_id, x.class_id },
                        principalTable: "classes",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "batches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    course_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    capacity = table.Column<int>(type: "integer", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_batches", x => x.id);
                    table.UniqueConstraint("ak_batches_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_batches_courses_tenant_id_course_id",
                        columns: x => new { x.tenant_id, x.course_id },
                        principalTable: "courses",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "batch_subjects",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_batch_subjects", x => new { x.tenant_id, x.batch_id, x.subject_id });
                    table.ForeignKey(
                        name: "fk_batch_subjects_batches_tenant_id_batch_id",
                        columns: x => new { x.tenant_id, x.batch_id },
                        principalTable: "batches",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_batch_subjects_subjects_tenant_id_subject_id",
                        columns: x => new { x.tenant_id, x.subject_id },
                        principalTable: "subjects",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "teacher_assignments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    teacher_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    teacher_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    section_id = table.Column<Guid>(type: "uuid", nullable: true),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_class_teacher = table.Column<bool>(type: "boolean", nullable: false),
                    assigned_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_teacher_assignments", x => x.id);
                    table.ForeignKey(
                        name: "fk_teacher_assignments_batches_tenant_id_batch_id",
                        columns: x => new { x.tenant_id, x.batch_id },
                        principalTable: "batches",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_teacher_assignments_sections_tenant_id_section_id",
                        columns: x => new { x.tenant_id, x.section_id },
                        principalTable: "sections",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_teacher_assignments_subjects_tenant_id_subject_id",
                        columns: x => new { x.tenant_id, x.subject_id },
                        principalTable: "subjects",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_academic_sessions_tenant_id_name_structure_type",
                table: "academic_sessions",
                columns: new[] { "tenant_id", "name", "structure_type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_batch_subjects_tenant_id_subject_id",
                table: "batch_subjects",
                columns: new[] { "tenant_id", "subject_id" });

            migrationBuilder.CreateIndex(
                name: "ix_batches_tenant_id_course_id_code",
                table: "batches",
                columns: new[] { "tenant_id", "course_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_class_subjects_tenant_id_subject_id",
                table: "class_subjects",
                columns: new[] { "tenant_id", "subject_id" });

            migrationBuilder.CreateIndex(
                name: "ix_classes_tenant_id_academic_session_id_code",
                table: "classes",
                columns: new[] { "tenant_id", "academic_session_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_courses_tenant_id_academic_session_id_code",
                table: "courses",
                columns: new[] { "tenant_id", "academic_session_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_rooms_tenant_id_branch_id_code",
                table: "rooms",
                columns: new[] { "tenant_id", "branch_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sections_tenant_id_class_id_name",
                table: "sections",
                columns: new[] { "tenant_id", "class_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_subjects_tenant_id_code",
                table: "subjects",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_teacher_assignments_tenant_id_batch_id",
                table: "teacher_assignments",
                columns: new[] { "tenant_id", "batch_id" });

            migrationBuilder.CreateIndex(
                name: "ix_teacher_assignments_tenant_id_section_id",
                table: "teacher_assignments",
                columns: new[] { "tenant_id", "section_id" });

            migrationBuilder.CreateIndex(
                name: "ix_teacher_assignments_tenant_id_subject_id",
                table: "teacher_assignments",
                columns: new[] { "tenant_id", "subject_id" });

            migrationBuilder.CreateIndex(
                name: "ix_teacher_assignments_tenant_id_teacher_employee_id",
                table: "teacher_assignments",
                columns: new[] { "tenant_id", "teacher_employee_id" });

            migrationBuilder.CreateIndex(
                name: "ix_teacher_assignments_tenant_id_teacher_user_id",
                table: "teacher_assignments",
                columns: new[] { "tenant_id", "teacher_user_id" });

            migrationBuilder.CreateIndex(
                name: "ix_timetable_entries_tenant_id_academic_session_id_status",
                table: "timetable_entries",
                columns: new[] { "tenant_id", "academic_session_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_timetable_entries_tenant_id_room_id",
                table: "timetable_entries",
                columns: new[] { "tenant_id", "room_id" });

            migrationBuilder.CreateIndex(
                name: "ix_timetable_entries_tenant_id_subject_id",
                table: "timetable_entries",
                columns: new[] { "tenant_id", "subject_id" });

            migrationBuilder.CreateIndex(
                name: "ix_timetable_entries_tenant_id_teacher_employee_id",
                table: "timetable_entries",
                columns: new[] { "tenant_id", "teacher_employee_id" });

            migrationBuilder.CreateIndex(
                name: "ix_timetable_periods_tenant_id_branch_id_sort_order",
                table: "timetable_periods",
                columns: new[] { "tenant_id", "branch_id", "sort_order" });

            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("academic_sessions"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("classes"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("sections"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("courses"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("batches"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("subjects"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("class_subjects"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("batch_subjects"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("teacher_assignments"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("rooms"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("timetable_periods"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("timetable_entries"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("timetable_entries"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("timetable_periods"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("rooms"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("teacher_assignments"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("batch_subjects"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("class_subjects"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("subjects"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("batches"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("courses"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("sections"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("classes"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("academic_sessions"));
            migrationBuilder.DropTable(
                name: "batch_subjects");

            migrationBuilder.DropTable(
                name: "class_subjects");

            migrationBuilder.DropTable(
                name: "teacher_assignments");

            migrationBuilder.DropTable(
                name: "timetable_entries");

            migrationBuilder.DropTable(
                name: "timetable_periods");

            migrationBuilder.DropTable(
                name: "batches");

            migrationBuilder.DropTable(
                name: "sections");

            migrationBuilder.DropTable(
                name: "rooms");

            migrationBuilder.DropTable(
                name: "subjects");

            migrationBuilder.DropTable(
                name: "courses");

            migrationBuilder.DropTable(
                name: "classes");

            migrationBuilder.DropTable(
                name: "academic_sessions");
        }
    }
}
