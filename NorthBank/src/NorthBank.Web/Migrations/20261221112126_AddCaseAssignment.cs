using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NorthBank.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddCaseAssignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AssignedTo",
                table: "FraudAlerts",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_FraudAlerts_AssignedTo",
                table: "FraudAlerts",
                column: "AssignedTo");

            migrationBuilder.AddForeignKey(
                name: "FK_FraudAlerts_Users_AssignedTo",
                table: "FraudAlerts",
                column: "AssignedTo",
                principalTable: "Users",
                principalColumn: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FraudAlerts_Users_AssignedTo",
                table: "FraudAlerts");

            migrationBuilder.DropIndex(
                name: "IX_FraudAlerts_AssignedTo",
                table: "FraudAlerts");

            migrationBuilder.DropColumn(
                name: "AssignedTo",
                table: "FraudAlerts");
        }
    }
}
