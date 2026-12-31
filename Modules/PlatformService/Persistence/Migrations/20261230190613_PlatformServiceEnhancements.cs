using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCare.Modules.Platform.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlatformServiceEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "attendance_threshold_percent",
                table: "tenant_settings",
                type: "integer",
                nullable: false,
                defaultValue: 75);

            migrationBuilder.AddColumn<string>(
                name: "gst_number",
                table: "tenant_settings",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "late_fee_grace_days",
                table: "tenant_settings",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<string>(
                name: "logo_object_key",
                table: "tenant_settings",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "primary_color_hex",
                table: "tenant_settings",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "#0f172a");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_checked_at_utc",
                table: "tenant_domains",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "verification_error",
                table: "tenant_domains",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "category",
                table: "institution_holidays",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Public");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "attendance_threshold_percent",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "gst_number",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "late_fee_grace_days",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "logo_object_key",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "primary_color_hex",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "last_checked_at_utc",
                table: "tenant_domains");

            migrationBuilder.DropColumn(
                name: "verification_error",
                table: "tenant_domains");

            migrationBuilder.DropColumn(
                name: "category",
                table: "institution_holidays");
        }
    }
}
