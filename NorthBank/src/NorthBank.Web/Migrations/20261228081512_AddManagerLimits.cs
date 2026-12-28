using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NorthBank.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddManagerLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ManagerAmount",
                table: "FraudRules",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ManagerScore",
                table: "FraudRules",
                type: "decimal(4,3)",
                precision: 4,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.UpdateData(
                table: "FraudRules",
                keyColumn: "RuleId",
                keyValue: 1,
                columns: new[] { "ManagerAmount", "ManagerScore" },
                values: new object[] { 2250m, 0.90m });

            migrationBuilder.AddCheckConstraint(
                name: "CK_FraudRules_ManagerAmount",
                table: "FraudRules",
                sql: "[ManagerAmount] >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_FraudRules_ManagerScore",
                table: "FraudRules",
                sql: "[ManagerScore] > 0.40 AND [ManagerScore] <= 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_FraudRules_ManagerAmount",
                table: "FraudRules");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FraudRules_ManagerScore",
                table: "FraudRules");

            migrationBuilder.DropColumn(
                name: "ManagerAmount",
                table: "FraudRules");

            migrationBuilder.DropColumn(
                name: "ManagerScore",
                table: "FraudRules");
        }
    }
}
