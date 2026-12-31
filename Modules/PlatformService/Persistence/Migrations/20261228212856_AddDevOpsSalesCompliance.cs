using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Platform.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDevOpsSalesCompliance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "platform_feature_flags",
                columns: table => new
                {
                    key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    display_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    rollout_percent = table.Column<int>(type: "integer", nullable: false),
                    environment = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_platform_feature_flags", x => x.key);
                });

            migrationBuilder.CreateTable(
                name: "platform_partners",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    partner_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    contact_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    contact_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    commission_rate_percent = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    approved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    approved_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_platform_partners", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "platform_partner_commissions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    partner_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trial_lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                    entry_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    period_label = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    basis_amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    rate_percent = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    commission_amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    reference = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    recorded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_platform_partner_commissions", x => x.id);
                    table.ForeignKey(
                        name: "fk_platform_partner_commissions_platform_partners_partner_id",
                        column: x => x.partner_id,
                        principalTable: "platform_partners",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "platform_trial_leads",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    institution_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    contact_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    contact_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    desired_plan_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    stage = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    assigned_sales_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    partner_id = table.Column<Guid>(type: "uuid", nullable: true),
                    linked_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    trial_ends_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    estimated_monthly_value = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_platform_trial_leads", x => x.id);
                    table.ForeignKey(
                        name: "fk_platform_trial_leads_platform_partners_partner_id",
                        column: x => x.partner_id,
                        principalTable: "platform_partners",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "ix_platform_partner_commissions_partner_id_period_label",
                table: "platform_partner_commissions",
                columns: new[] { "partner_id", "period_label" });

            migrationBuilder.CreateIndex(
                name: "ix_platform_partners_code",
                table: "platform_partners",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_platform_partners_status",
                table: "platform_partners",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_platform_trial_leads_assigned_sales_user_id_stage",
                table: "platform_trial_leads",
                columns: new[] { "assigned_sales_user_id", "stage" });

            migrationBuilder.CreateIndex(
                name: "ix_platform_trial_leads_partner_id",
                table: "platform_trial_leads",
                column: "partner_id");

            migrationBuilder.Sql("""
                ALTER TABLE public.platform_feature_flags
                    ADD CONSTRAINT ck_platform_feature_flags_rollout CHECK (rollout_percent BETWEEN 0 AND 100);
                ALTER TABLE public.platform_partners
                    ADD CONSTRAINT ck_platform_partners_rate CHECK (commission_rate_percent BETWEEN 0 AND 50);
                ALTER TABLE public.platform_partner_commissions
                    ADD CONSTRAINT ck_platform_partner_commissions_nonneg CHECK (commission_amount >= 0 AND basis_amount >= 0);

                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE
                            public.platform_feature_flags,
                            public.platform_partners,
                            public.platform_trial_leads
                            TO educare_app;
                        GRANT SELECT, INSERT ON TABLE public.platform_partner_commissions TO educare_app;
                        REVOKE UPDATE, DELETE, TRUNCATE ON TABLE public.platform_partner_commissions FROM educare_app;
                    END IF;
                END
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "platform_feature_flags");

            migrationBuilder.DropTable(
                name: "platform_partner_commissions");

            migrationBuilder.DropTable(
                name: "platform_trial_leads");

            migrationBuilder.DropTable(
                name: "platform_partners");
        }
    }
}
