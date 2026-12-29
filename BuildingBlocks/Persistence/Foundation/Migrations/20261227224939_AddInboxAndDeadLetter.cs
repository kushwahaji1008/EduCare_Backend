#pragma warning disable CA1861
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCore.BuildingBlocks.Persistence.Foundation.Migrations
{
    /// <inheritdoc />
    public partial class AddInboxAndDeadLetter : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "dead_letter_messages",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    original_outbox_message_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    payload_json = table.Column<string>(type: "jsonb", nullable: false),
                    correlation_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    dead_lettered_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    is_replayed = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_dead_letter_messages", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    message_key = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    consumer_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    event_type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    processed_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inbox_messages", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_dead_letter_tenant_time",
                table: "dead_letter_messages",
                columns: new[] { "tenant_id", "dead_lettered_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ux_inbox_consumer_message",
                table: "inbox_messages",
                columns: new[] { "consumer_name", "message_key" },
                unique: true);
            // SEC-TEN-002: Enforce PostgreSQL ENABLE + FORCE RLS
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRlsWithNullableTenant("inbox_messages"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRlsWithNullableTenant("dead_letter_messages"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("inbox_messages"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("dead_letter_messages"));

            migrationBuilder.DropTable(
                name: "dead_letter_messages");

            migrationBuilder.DropTable(
                name: "inbox_messages");
        }
    }
}

