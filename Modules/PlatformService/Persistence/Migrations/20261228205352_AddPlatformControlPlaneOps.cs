using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCore.Modules.Platform.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlatformControlPlaneOps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "ak_subscription_invoices_tenant_id",
                table: "subscription_invoices",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.CreateTable(
                name: "platform_notices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    body = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    severity = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    is_published = table.Column<bool>(type: "boolean", nullable: false),
                    starts_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ends_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_platform_notices", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "platform_support_tickets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ticket_number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    assigned_to_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    category = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    priority = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    resolved_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_platform_support_tickets", x => x.id);
                    table.UniqueConstraint("ak_platform_support_tickets_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_platform_support_tickets_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "subscription_invoice_transactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    transaction_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    payment_reference = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    related_transaction_id = table.Column<Guid>(type: "uuid", nullable: true),
                    requested_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    approved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    decided_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_subscription_invoice_transactions", x => x.id);
                    table.ForeignKey(
                        name: "fk_subscription_invoice_transactions_subscription_invoices_ten",
                        columns: x => new { x.tenant_id, x.invoice_id },
                        principalTable: "subscription_invoices",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "platform_support_access_grants",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ticket_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    approved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    revoked_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    scope = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    duration_minutes = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    decision_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    requested_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    decided_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    expires_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    revoked_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_platform_support_access_grants", x => x.id);
                    table.ForeignKey(
                        name: "fk_platform_support_access_grants_platform_support_tickets_ten",
                        columns: x => new { x.tenant_id, x.ticket_id },
                        principalTable: "platform_support_tickets",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "platform_support_ticket_messages",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ticket_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    author_display_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    body = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    is_internal_note = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_platform_support_ticket_messages", x => x.id);
                    table.ForeignKey(
                        name: "fk_platform_support_ticket_messages_platform_support_tickets_t",
                        columns: x => new { x.tenant_id, x.ticket_id },
                        principalTable: "platform_support_tickets",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_platform_notices_is_published_starts_at_utc_ends_at_utc",
                table: "platform_notices",
                columns: new[] { "is_published", "starts_at_utc", "ends_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_platform_support_access_grants_tenant_id_status_expires_at_",
                table: "platform_support_access_grants",
                columns: new[] { "tenant_id", "status", "expires_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_platform_support_access_grants_tenant_id_ticket_id",
                table: "platform_support_access_grants",
                columns: new[] { "tenant_id", "ticket_id" });

            migrationBuilder.CreateIndex(
                name: "ix_platform_support_ticket_messages_tenant_id_ticket_id_create",
                table: "platform_support_ticket_messages",
                columns: new[] { "tenant_id", "ticket_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_platform_support_tickets_tenant_id_status_updated_at_utc",
                table: "platform_support_tickets",
                columns: new[] { "tenant_id", "status", "updated_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_platform_support_tickets_ticket_number",
                table: "platform_support_tickets",
                column: "ticket_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_subscription_invoice_transactions_related_transaction_id",
                table: "subscription_invoice_transactions",
                column: "related_transaction_id");

            migrationBuilder.CreateIndex(
                name: "ix_subscription_invoice_transactions_status_transaction_type",
                table: "subscription_invoice_transactions",
                columns: new[] { "status", "transaction_type" });

            migrationBuilder.CreateIndex(
                name: "ix_subscription_invoice_transactions_tenant_id_invoice_id_crea",
                table: "subscription_invoice_transactions",
                columns: new[] { "tenant_id", "invoice_id", "created_at_utc" });

            migrationBuilder.Sql("""
                CREATE SEQUENCE IF NOT EXISTS public.support_ticket_seq START 1 INCREMENT 1;
                CREATE SEQUENCE IF NOT EXISTS public.saas_invoice_seq START 1 INCREMENT 1;

                ALTER TABLE public.platform_support_access_grants
                    ADD CONSTRAINT ck_support_access_grants_duration CHECK (duration_minutes BETWEEN 15 AND 240);
                ALTER TABLE public.subscription_invoice_transactions
                    ADD CONSTRAINT ck_subscription_invoice_transactions_amount_pos CHECK (amount > 0);

                DO $$
                DECLARE
                    v_tbl text;
                BEGIN
                    FOREACH v_tbl IN ARRAY ARRAY[
                        'platform_support_tickets',
                        'platform_support_ticket_messages',
                        'platform_support_access_grants',
                        'subscription_invoice_transactions'
                    ]
                    LOOP
                        EXECUTE format('ALTER TABLE public.%I ENABLE ROW LEVEL SECURITY;', v_tbl);
                        EXECUTE format('ALTER TABLE public.%I FORCE ROW LEVEL SECURITY;', v_tbl);
                        EXECUTE format('DROP POLICY IF EXISTS %I ON public.%I;', v_tbl || '_isolation', v_tbl);
                        EXECUTE format(
                            'CREATE POLICY %I ON public.%I USING (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid OR current_setting(''app.platform_scope'', true) = ''true'') WITH CHECK (tenant_id = NULLIF(current_setting(''app.tenant_id'', true), '''')::uuid OR current_setting(''app.platform_scope'', true) = ''true'');',
                            v_tbl || '_isolation', v_tbl);
                    END LOOP;

                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educore_app') THEN
                        GRANT USAGE, SELECT ON SEQUENCE public.support_ticket_seq TO educore_app;
                        GRANT USAGE, SELECT ON SEQUENCE public.saas_invoice_seq TO educore_app;
                        GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE
                            public.platform_support_tickets,
                            public.platform_support_ticket_messages,
                            public.platform_support_access_grants,
                            public.platform_notices
                            TO educore_app;
                        GRANT SELECT, INSERT ON TABLE public.subscription_invoice_transactions TO educore_app;
                        REVOKE UPDATE, DELETE, TRUNCATE ON TABLE public.subscription_invoice_transactions FROM educore_app;
                    END IF;
                END
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "platform_notices");

            migrationBuilder.DropTable(
                name: "platform_support_access_grants");

            migrationBuilder.DropTable(
                name: "platform_support_ticket_messages");

            migrationBuilder.DropTable(
                name: "subscription_invoice_transactions");

            migrationBuilder.DropTable(
                name: "platform_support_tickets");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_subscription_invoices_tenant_id",
                table: "subscription_invoices");

            migrationBuilder.Sql("""
                DROP SEQUENCE IF EXISTS public.support_ticket_seq;
                DROP SEQUENCE IF EXISTS public.saas_invoice_seq;
                """);
        }
    }
}
