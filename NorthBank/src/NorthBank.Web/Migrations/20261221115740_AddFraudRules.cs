using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NorthBank.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddFraudRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FraudRules",
                columns: table => new
                {
                    RuleId = table.Column<int>(type: "int", nullable: false),
                    HoldScore = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: false),
                    LargeAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    FastTransfers = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FraudRules", x => x.RuleId);
                    table.CheckConstraint("CK_FraudRules_FastTransfers", "[FastTransfers] >= 2");
                    table.CheckConstraint("CK_FraudRules_HoldScore", "[HoldScore] > 0.40 AND [HoldScore] <= 1");
                    table.CheckConstraint("CK_FraudRules_LargeAmount", "[LargeAmount] >= 1");
                });

            migrationBuilder.InsertData(
                table: "FraudRules",
                columns: new[] { "RuleId", "FastTransfers", "HoldScore", "LargeAmount", "Version" },
                values: new object[] { 1, 3, 0.70m, 1000m, 1 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FraudRules");
        }
    }
}
