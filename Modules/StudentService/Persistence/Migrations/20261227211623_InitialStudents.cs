using System;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCore.Modules.Students.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialStudents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "guardians",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    linked_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    full_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    occupation = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    address_line = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_guardians", x => x.id);
                    table.UniqueConstraint("ak_guardians_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "students",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    admission_id = table.Column<Guid>(type: "uuid", nullable: true),
                    linked_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    admission_number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    enrolled_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_students", x => x.id);
                    table.UniqueConstraint("ak_students_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "enrollments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    academic_session_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    class_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    section_name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    course_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    batch_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    roll_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    is_current = table.Column<bool>(type: "boolean", nullable: false),
                    start_date_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    end_date_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_enrollments", x => x.id);
                    table.ForeignKey(
                        name: "fk_enrollments_students_tenant_id_student_id",
                        columns: x => new { x.tenant_id, x.student_id },
                        principalTable: "students",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "student_documents",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    original_file_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    storage_object_key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    content_type = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    sha256checksum = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    scan_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    retention_until_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    uploaded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    uploaded_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_documents", x => x.id);
                    table.ForeignKey(
                        name: "fk_student_documents_students_tenant_id_student_id",
                        columns: x => new { x.tenant_id, x.student_id },
                        principalTable: "students",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "student_guardians",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    guardian_id = table.Column<Guid>(type: "uuid", nullable: false),
                    relationship_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    can_view_attendance = table.Column<bool>(type: "boolean", nullable: false),
                    can_view_fees = table.Column<bool>(type: "boolean", nullable: false),
                    can_view_results = table.Column<bool>(type: "boolean", nullable: false),
                    can_receive_notifications = table.Column<bool>(type: "boolean", nullable: false),
                    is_authorized_pickup = table.Column<bool>(type: "boolean", nullable: false),
                    linked_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_guardians", x => x.id);
                    table.ForeignKey(
                        name: "fk_student_guardians_guardians_tenant_id_guardian_id",
                        columns: x => new { x.tenant_id, x.guardian_id },
                        principalTable: "guardians",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_student_guardians_students_tenant_id_student_id",
                        columns: x => new { x.tenant_id, x.student_id },
                        principalTable: "students",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "student_notes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    content = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    is_confidential = table.Column<bool>(type: "boolean", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_notes", x => x.id);
                    table.ForeignKey(
                        name: "fk_student_notes_students_tenant_id_student_id",
                        columns: x => new { x.tenant_id, x.student_id },
                        principalTable: "students",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "student_profiles",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date_of_birth = table.Column<DateOnly>(type: "date", nullable: true),
                    gender = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    blood_group = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                    address_line = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    state = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    postal_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    emergency_contact_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    emergency_contact_phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    medical_notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_profiles", x => new { x.tenant_id, x.student_id });
                    table.ForeignKey(
                        name: "fk_student_profiles_students_tenant_id_student_id",
                        columns: x => new { x.tenant_id, x.student_id },
                        principalTable: "students",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "student_transfers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    transfer_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    from_branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    to_branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    from_group = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    to_group = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    effective_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_transfers", x => x.id);
                    table.ForeignKey(
                        name: "fk_student_transfers_students_tenant_id_student_id",
                        columns: x => new { x.tenant_id, x.student_id },
                        principalTable: "students",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_enrollments_tenant_id_student_id_is_current",
                table: "enrollments",
                columns: new[] { "tenant_id", "student_id", "is_current" });

            migrationBuilder.CreateIndex(
                name: "ix_guardians_tenant_id_linked_user_id",
                table: "guardians",
                columns: new[] { "tenant_id", "linked_user_id" });

            migrationBuilder.CreateIndex(
                name: "ix_guardians_tenant_id_phone",
                table: "guardians",
                columns: new[] { "tenant_id", "phone" });

            migrationBuilder.CreateIndex(
                name: "ix_student_documents_tenant_id_student_id",
                table: "student_documents",
                columns: new[] { "tenant_id", "student_id" });

            migrationBuilder.CreateIndex(
                name: "ix_student_guardians_tenant_id_guardian_id",
                table: "student_guardians",
                columns: new[] { "tenant_id", "guardian_id" });

            migrationBuilder.CreateIndex(
                name: "ix_student_guardians_tenant_id_student_id_guardian_id",
                table: "student_guardians",
                columns: new[] { "tenant_id", "student_id", "guardian_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_student_notes_tenant_id_student_id_created_at_utc",
                table: "student_notes",
                columns: new[] { "tenant_id", "student_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_student_transfers_tenant_id_student_id_effective_at_utc",
                table: "student_transfers",
                columns: new[] { "tenant_id", "student_id", "effective_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_students_tenant_id_admission_number",
                table: "students",
                columns: new[] { "tenant_id", "admission_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_students_tenant_id_branch_id_status",
                table: "students",
                columns: new[] { "tenant_id", "branch_id", "status" });

            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("students"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("student_profiles"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("guardians"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("student_guardians"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("enrollments"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("student_transfers"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("student_notes"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("student_documents"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("student_documents"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("student_notes"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("student_transfers"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("enrollments"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("student_guardians"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("guardians"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("student_profiles"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("students"));
            migrationBuilder.DropTable(
                name: "enrollments");

            migrationBuilder.DropTable(
                name: "student_documents");

            migrationBuilder.DropTable(
                name: "student_guardians");

            migrationBuilder.DropTable(
                name: "student_notes");

            migrationBuilder.DropTable(
                name: "student_profiles");

            migrationBuilder.DropTable(
                name: "student_transfers");

            migrationBuilder.DropTable(
                name: "guardians");

            migrationBuilder.DropTable(
                name: "students");
        }
    }
}
