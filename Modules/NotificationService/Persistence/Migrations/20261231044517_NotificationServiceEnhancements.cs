using System;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Communications.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NotificationServiceEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at_utc",
                table: "notification_templates",
                type: "timestamptz",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<Guid>(
                name: "created_by_user_id",
                table: "notification_templates",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "event_key",
                table: "notification_templates",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "provider_template_id",
                table: "notification_templates",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "notification_templates",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "version",
                table: "notification_templates",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<Guid>(
                name: "announcement_id",
                table: "notification_deliveries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "attempt_count",
                table: "notification_deliveries",
                type: "smallint",
                nullable: false,
                defaultValue: (short)1);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "delivered_at_utc",
                table: "notification_deliveries",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "destination_masked",
                table: "notification_deliveries",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "notification_id",
                table: "notification_deliveries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "notification_deliveries",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "action_url",
                table: "in_app_notifications",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "created_by_user_id",
                table: "in_app_notifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "priority",
                table: "in_app_notifications",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Normal");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at_utc",
                table: "in_app_notifications",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "announcements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    target_scope_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    target_scope_ids_json = table.Column<string>(type: "jsonb", nullable: true),
                    title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    body = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    channels_json = table.Column<string>(type: "jsonb", nullable: false),
                    category = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    priority = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    attachment_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    estimated_recipients = table.Column<int>(type: "integer", nullable: false),
                    estimated_credits = table.Column<int>(type: "integer", nullable: false),
                    scheduled_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    sent_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_announcements", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "notification_credit_transactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tx_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    amount = table.Column<int>(type: "integer", nullable: false),
                    balance_after = table.Column<int>(type: "integer", nullable: false),
                    reference_id = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    performed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notification_credit_transactions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "notification_dead_letters",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    job_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    recipient_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    destination_masked = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    error_summary = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    resolved_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    resolved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notification_dead_letters", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "notification_dispatch_jobs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    event_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    category = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    announcement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notification_id = table.Column<Guid>(type: "uuid", nullable: true),
                    recipient_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    destination_address = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    destination_masked = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    body = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    locale = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    provider_template_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    template_parameters_json = table.Column<string>(type: "jsonb", nullable: true),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    next_attempt_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    last_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    credit_reference_id = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notification_dispatch_jobs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "notification_idempotency_records",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    event_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notification_idempotency_records", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "notification_provider_webhook_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    provider_event_id = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    provider_message_id = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    status_reported = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    signature_valid = table.Column<bool>(type: "boolean", nullable: false),
                    payload_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    received_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notification_provider_webhook_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "notification_template_versions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    template_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    subject_template = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    body_template = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    provider_template_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    changed_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notification_template_versions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tenant_message_usage",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    credit_balance = table.Column<int>(type: "integer", nullable: false),
                    sms_used = table.Column<int>(type: "integer", nullable: false),
                    whats_app_used = table.Column<int>(type: "integer", nullable: false),
                    email_sent = table.Column<int>(type: "integer", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tenant_message_usage", x => x.tenant_id);
                    table.CheckConstraint("ck_tenant_message_usage_non_negative", "credit_balance >= 0");
                });

            migrationBuilder.CreateTable(
                name: "user_notification_preferences",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    in_app_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    email_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    sms_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    whats_app_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_notification_preferences", x => new { x.tenant_id, x.user_id, x.category });
                });

            migrationBuilder.CreateIndex(
                name: "ix_notification_templates_tenant_id_event_key_channel_locale",
                table: "notification_templates",
                columns: new[] { "tenant_id", "event_key", "channel", "locale" });

            migrationBuilder.CreateIndex(
                name: "ix_notification_deliveries_tenant_id_provider_reference",
                table: "notification_deliveries",
                columns: new[] { "tenant_id", "provider_reference" });

            migrationBuilder.CreateIndex(
                name: "ix_announcements_tenant_id_status_scheduled_at_utc",
                table: "announcements",
                columns: new[] { "tenant_id", "status", "scheduled_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_notification_credit_transactions_tenant_id_created_at_utc",
                table: "notification_credit_transactions",
                columns: new[] { "tenant_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_notification_credit_transactions_tenant_id_reference_id_tx_",
                table: "notification_credit_transactions",
                columns: new[] { "tenant_id", "reference_id", "tx_type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_notification_dead_letters_tenant_id_resolved_at_utc_created",
                table: "notification_dead_letters",
                columns: new[] { "tenant_id", "resolved_at_utc", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_notification_dispatch_jobs_tenant_id_idempotency_key",
                table: "notification_dispatch_jobs",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_notification_dispatch_jobs_tenant_id_status_next_attempt_at",
                table: "notification_dispatch_jobs",
                columns: new[] { "tenant_id", "status", "next_attempt_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_notification_idempotency_records_tenant_id_idempotency_key",
                table: "notification_idempotency_records",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_notification_provider_webhook_logs_tenant_id_provider_name_",
                table: "notification_provider_webhook_logs",
                columns: new[] { "tenant_id", "provider_name", "provider_event_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_notification_template_versions_tenant_id_template_id_version",
                table: "notification_template_versions",
                columns: new[] { "tenant_id", "template_id", "version" },
                unique: true);

            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("announcements"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("notification_credit_transactions"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("notification_dead_letters"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("notification_dispatch_jobs"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("notification_idempotency_records"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("notification_provider_webhook_logs"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("notification_template_versions"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("tenant_message_usage"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("user_notification_preferences"));
            migrationBuilder.Sql(RlsMigrationSql.EnforceAppendOnlyForAppRole("notification_credit_transactions"));
            migrationBuilder.Sql(RlsMigrationSql.EnforceAppendOnlyForAppRole("notification_provider_webhook_logs"));
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON public.announcements, public.notification_dead_letters, public.notification_dispatch_jobs, public.notification_idempotency_records, public.notification_template_versions, public.tenant_message_usage, public.user_notification_preferences TO educare_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("user_notification_preferences"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("tenant_message_usage"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("notification_template_versions"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("notification_provider_webhook_logs"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("notification_idempotency_records"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("notification_dispatch_jobs"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("notification_dead_letters"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("notification_credit_transactions"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("announcements"));

            migrationBuilder.DropTable(
                name: "announcements");

            migrationBuilder.DropTable(
                name: "notification_credit_transactions");

            migrationBuilder.DropTable(
                name: "notification_dead_letters");

            migrationBuilder.DropTable(
                name: "notification_dispatch_jobs");

            migrationBuilder.DropTable(
                name: "notification_idempotency_records");

            migrationBuilder.DropTable(
                name: "notification_provider_webhook_logs");

            migrationBuilder.DropTable(
                name: "notification_template_versions");

            migrationBuilder.DropTable(
                name: "tenant_message_usage");

            migrationBuilder.DropTable(
                name: "user_notification_preferences");

            migrationBuilder.DropIndex(
                name: "ix_notification_templates_tenant_id_event_key_channel_locale",
                table: "notification_templates");

            migrationBuilder.DropIndex(
                name: "ix_notification_deliveries_tenant_id_provider_reference",
                table: "notification_deliveries");

            migrationBuilder.DropColumn(
                name: "created_at_utc",
                table: "notification_templates");

            migrationBuilder.DropColumn(
                name: "created_by_user_id",
                table: "notification_templates");

            migrationBuilder.DropColumn(
                name: "event_key",
                table: "notification_templates");

            migrationBuilder.DropColumn(
                name: "provider_template_id",
                table: "notification_templates");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "notification_templates");

            migrationBuilder.DropColumn(
                name: "version",
                table: "notification_templates");

            migrationBuilder.DropColumn(
                name: "announcement_id",
                table: "notification_deliveries");

            migrationBuilder.DropColumn(
                name: "attempt_count",
                table: "notification_deliveries");

            migrationBuilder.DropColumn(
                name: "delivered_at_utc",
                table: "notification_deliveries");

            migrationBuilder.DropColumn(
                name: "destination_masked",
                table: "notification_deliveries");

            migrationBuilder.DropColumn(
                name: "notification_id",
                table: "notification_deliveries");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "notification_deliveries");

            migrationBuilder.DropColumn(
                name: "action_url",
                table: "in_app_notifications");

            migrationBuilder.DropColumn(
                name: "created_by_user_id",
                table: "in_app_notifications");

            migrationBuilder.DropColumn(
                name: "priority",
                table: "in_app_notifications");

            migrationBuilder.DropColumn(
                name: "updated_at_utc",
                table: "in_app_notifications");
        }
    }
}
