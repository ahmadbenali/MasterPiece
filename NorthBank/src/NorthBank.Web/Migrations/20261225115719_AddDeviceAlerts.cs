using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NorthBank.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddDeviceAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "ReviewedUpTo",
                table: "LoginSessions",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReviewedUpTo",
                table: "LoginSessions");
        }
    }
}
