using System;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Finance.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FinanceServiceEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "address",
                table: "vendors",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "vendors",
                type: "timestamptz",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "vendors",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "system");

            migrationBuilder.AddColumn<string>(
                name: "notes",
                table: "vendors",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "phone",
                table: "vendors",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "vendors",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "notes",
                table: "payments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "provider_order_id",
                table: "payments",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "receipt_object_key",
                table: "payments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "payments",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "academic_session_id",
                table: "fee_structures",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                table: "fee_structures",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "fee_structures",
                type: "timestamptz",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "fee_structures",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "system");

            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "fee_structures",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "scope_id",
                table: "fee_structures",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "scope_type",
                table: "fee_structures",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "fee_structures",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_optional",
                table: "fee_structure_items",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "decision_notes",
                table: "fee_refunds",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "processed_at_utc",
                table: "fee_refunds",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "fee_refunds",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pdf_object_key",
                table: "fee_receipts",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "academic_session_id",
                table: "fee_invoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "fee_invoices",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "system");

            migrationBuilder.AddColumn<Guid>(
                name: "fee_structure_id",
                table: "fee_invoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "instalment_number",
                table: "fee_invoices",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "invoice_pdf_object_key",
                table: "fee_invoices",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "fee_invoices",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                table: "fee_concessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "decision_notes",
                table: "fee_concessions",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "fee_concessions",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "fee_categories",
                type: "timestamptz",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "fee_categories",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "system");

            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "fee_categories",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "fee_categories",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "approved_at_utc",
                table: "expenses",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "approved_by_user_id",
                table: "expenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "bill_object_key",
                table: "expenses",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "decision_notes",
                table: "expenses",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "expense_account_id",
                table: "expenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "paid_at_utc",
                table: "expenses",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "payment_account_id",
                table: "expenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payment_reference",
                table: "expenses",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "expenses",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "PendingApproval");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "expenses",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "accounts",
                type: "timestamptz",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                table: "accounts",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "system");

            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "accounts",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_system",
                table: "accounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "parent_account_id",
                table: "accounts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "accounts",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "fee_invoice_fines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fee_invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    is_waived = table.Column<bool>(type: "boolean", nullable: false),
                    applied_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    applied_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fee_invoice_fines", x => x.id);
                    table.CheckConstraint("ck_fee_invoice_fines_amount_positive", "amount > 0");
                    table.ForeignKey(
                        name: "fk_fee_invoice_fines_fee_invoices_tenant_id_fee_invoice_id",
                        columns: x => new { x.tenant_id, x.fee_invoice_id },
                        principalTable: "fee_invoices",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "journal_drafts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    draft_number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    entry_date = table.Column<DateOnly>(type: "date", nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    reference_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    reference_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    posted_journal_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_journal_drafts", x => x.id);
                    table.UniqueConstraint("ak_journal_drafts_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "student_fee_assignments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fee_structure_id = table.Column<Guid>(type: "uuid", nullable: false),
                    academic_session_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    assigned_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    assigned_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_fee_assignments", x => x.id);
                    table.ForeignKey(
                        name: "fk_student_fee_assignments_fee_structures_tenant_id_fee_struct",
                        columns: x => new { x.tenant_id, x.fee_structure_id },
                        principalTable: "fee_structures",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "journal_draft_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    journal_draft_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    debit_amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    credit_amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    memo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_journal_draft_lines", x => x.id);
                    table.CheckConstraint("ck_journal_draft_lines_non_negative", "debit_amount >= 0 AND credit_amount >= 0");
                    table.ForeignKey(
                        name: "fk_journal_draft_lines_accounts_tenant_id_account_id",
                        columns: x => new { x.tenant_id, x.account_id },
                        principalTable: "accounts",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_journal_draft_lines_journal_drafts_tenant_id_journal_draft_",
                        columns: x => new { x.tenant_id, x.journal_draft_id },
                        principalTable: "journal_drafts",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_payments_tenant_id_branch_id_received_at_utc",
                table: "payments",
                columns: new[] { "tenant_id", "branch_id", "received_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_payments_tenant_id_provider_order_id",
                table: "payments",
                columns: new[] { "tenant_id", "provider_order_id" });

            migrationBuilder.CreateIndex(
                name: "ix_fee_structures_tenant_id_branch_id_academic_session_id",
                table: "fee_structures",
                columns: new[] { "tenant_id", "branch_id", "academic_session_id" });

            migrationBuilder.CreateIndex(
                name: "ix_fee_refunds_tenant_id_status",
                table: "fee_refunds",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_fee_invoices_tenant_id_branch_id_due_date",
                table: "fee_invoices",
                columns: new[] { "tenant_id", "branch_id", "due_date" });

            migrationBuilder.CreateIndex(
                name: "ix_fee_invoices_tenant_id_student_id_fee_structure_id_academic",
                table: "fee_invoices",
                columns: new[] { "tenant_id", "student_id", "fee_structure_id", "academic_session_id", "instalment_number" });

            migrationBuilder.CreateIndex(
                name: "ix_fee_concessions_tenant_id_status",
                table: "fee_concessions",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_expenses_tenant_id_status",
                table: "expenses",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_fee_invoice_fines_tenant_id_fee_invoice_id",
                table: "fee_invoice_fines",
                columns: new[] { "tenant_id", "fee_invoice_id" });

            migrationBuilder.CreateIndex(
                name: "ix_journal_draft_lines_tenant_id_account_id",
                table: "journal_draft_lines",
                columns: new[] { "tenant_id", "account_id" });

            migrationBuilder.CreateIndex(
                name: "ix_journal_draft_lines_tenant_id_journal_draft_id",
                table: "journal_draft_lines",
                columns: new[] { "tenant_id", "journal_draft_id" });

            migrationBuilder.CreateIndex(
                name: "ix_journal_drafts_tenant_id_draft_number",
                table: "journal_drafts",
                columns: new[] { "tenant_id", "draft_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_journal_drafts_tenant_id_status",
                table: "journal_drafts",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_student_fee_assignments_tenant_id_fee_structure_id",
                table: "student_fee_assignments",
                columns: new[] { "tenant_id", "fee_structure_id" });

            migrationBuilder.CreateIndex(
                name: "ix_student_fee_assignments_tenant_id_student_id_fee_structure_",
                table: "student_fee_assignments",
                columns: new[] { "tenant_id", "student_id", "fee_structure_id", "academic_session_id" },
                unique: true);

            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("fee_invoice_fines"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("student_fee_assignments"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("journal_drafts"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("journal_draft_lines"));
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON public.fee_invoice_fines, public.student_fee_assignments, public.journal_drafts, public.journal_draft_lines TO educare_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("journal_draft_lines"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("journal_drafts"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("student_fee_assignments"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("fee_invoice_fines"));

            migrationBuilder.DropTable(
                name: "fee_invoice_fines");

            migrationBuilder.DropTable(
                name: "journal_draft_lines");

            migrationBuilder.DropTable(
                name: "student_fee_assignments");

            migrationBuilder.DropTable(
                name: "journal_drafts");

            migrationBuilder.DropIndex(
                name: "ix_payments_tenant_id_branch_id_received_at_utc",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ix_payments_tenant_id_provider_order_id",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ix_fee_structures_tenant_id_branch_id_academic_session_id",
                table: "fee_structures");

            migrationBuilder.DropIndex(
                name: "ix_fee_refunds_tenant_id_status",
                table: "fee_refunds");

            migrationBuilder.DropIndex(
                name: "ix_fee_invoices_tenant_id_branch_id_due_date",
                table: "fee_invoices");

            migrationBuilder.DropIndex(
                name: "ix_fee_invoices_tenant_id_student_id_fee_structure_id_academic",
                table: "fee_invoices");

            migrationBuilder.DropIndex(
                name: "ix_fee_concessions_tenant_id_status",
                table: "fee_concessions");

            migrationBuilder.DropIndex(
                name: "ix_expenses_tenant_id_status",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "address",
                table: "vendors");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "vendors");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "vendors");

            migrationBuilder.DropColumn(
                name: "notes",
                table: "vendors");

            migrationBuilder.DropColumn(
                name: "phone",
                table: "vendors");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "vendors");

            migrationBuilder.DropColumn(
                name: "notes",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "provider_order_id",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "receipt_object_key",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "academic_session_id",
                table: "fee_structures");

            migrationBuilder.DropColumn(
                name: "branch_id",
                table: "fee_structures");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "fee_structures");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "fee_structures");

            migrationBuilder.DropColumn(
                name: "description",
                table: "fee_structures");

            migrationBuilder.DropColumn(
                name: "scope_id",
                table: "fee_structures");

            migrationBuilder.DropColumn(
                name: "scope_type",
                table: "fee_structures");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "fee_structures");

            migrationBuilder.DropColumn(
                name: "is_optional",
                table: "fee_structure_items");

            migrationBuilder.DropColumn(
                name: "decision_notes",
                table: "fee_refunds");

            migrationBuilder.DropColumn(
                name: "processed_at_utc",
                table: "fee_refunds");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "fee_refunds");

            migrationBuilder.DropColumn(
                name: "pdf_object_key",
                table: "fee_receipts");

            migrationBuilder.DropColumn(
                name: "academic_session_id",
                table: "fee_invoices");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "fee_invoices");

            migrationBuilder.DropColumn(
                name: "fee_structure_id",
                table: "fee_invoices");

            migrationBuilder.DropColumn(
                name: "instalment_number",
                table: "fee_invoices");

            migrationBuilder.DropColumn(
                name: "invoice_pdf_object_key",
                table: "fee_invoices");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "fee_invoices");

            migrationBuilder.DropColumn(
                name: "branch_id",
                table: "fee_concessions");

            migrationBuilder.DropColumn(
                name: "decision_notes",
                table: "fee_concessions");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "fee_concessions");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "fee_categories");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "fee_categories");

            migrationBuilder.DropColumn(
                name: "description",
                table: "fee_categories");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "fee_categories");

            migrationBuilder.DropColumn(
                name: "approved_at_utc",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "approved_by_user_id",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "bill_object_key",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "decision_notes",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "expense_account_id",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "paid_at_utc",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "payment_account_id",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "payment_reference",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "status",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "description",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "is_system",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "parent_account_id",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "accounts");
        }
    }
}
