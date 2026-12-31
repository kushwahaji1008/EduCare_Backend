using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCare.Modules.Identity.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlatformStaffRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "platform_role_code",
                table: "users",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "platform_role_code",
                table: "users");
        }
    }
}
