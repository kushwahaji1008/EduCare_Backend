using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCare.Modules.Identity.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IdentityServiceEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_used_at_utc",
                table: "tenant_api_keys",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ip_allowlist_cidrs",
                table: "security_policies",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "min_password_length",
                table: "security_policies",
                type: "integer",
                nullable: false,
                defaultValue: 8);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "last_used_at_utc",
                table: "tenant_api_keys");

            migrationBuilder.DropColumn(
                name: "ip_allowlist_cidrs",
                table: "security_policies");

            migrationBuilder.DropColumn(
                name: "min_password_length",
                table: "security_policies");
        }
    }
}
