using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NorthBank.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddSavingsPots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_Type",
                table: "Transactions");

            migrationBuilder.AddColumn<int>(
                name: "PotId",
                table: "Transactions",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SavingsPots",
                columns: table => new
                {
                    PotId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    GoalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Balance = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ClosedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavingsPots", x => x.PotId);
                    table.CheckConstraint("CK_SavingsPots_Balance", "[Balance] >= 0");
                    table.CheckConstraint("CK_SavingsPots_ClosedIsEmpty", "[Status] = N'Open' OR [Balance] = 0");
                    table.CheckConstraint("CK_SavingsPots_Goal", "[GoalAmount] > 0");
                    table.CheckConstraint("CK_SavingsPots_Status", "[Status] IN (N'Open', N'Closed')");
                    table.ForeignKey(
                        name: "FK_SavingsPots_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "CustomerId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_PotId",
                table: "Transactions",
                column: "PotId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_Type",
                table: "Transactions",
                sql: "[TransactionType] IN (N'Transfer', N'CardPayment', N'Deposit', N'Salary', N'Withdrawal', N'Subscription', N'Fee', N'Interest', N'Refund', N'PotIn', N'PotOut')");

            migrationBuilder.CreateIndex(
                name: "UX_SavingsPots_OpenName",
                table: "SavingsPots",
                columns: new[] { "CustomerId", "Name" },
                unique: true,
                filter: "[Status] = N'Open'");

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_SavingsPots_PotId",
                table: "Transactions",
                column: "PotId",
                principalTable: "SavingsPots",
                principalColumn: "PotId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_SavingsPots_PotId",
                table: "Transactions");

            migrationBuilder.DropTable(
                name: "SavingsPots");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_PotId",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_Type",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "PotId",
                table: "Transactions");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_Type",
                table: "Transactions",
                sql: "[TransactionType] IN (N'Transfer', N'CardPayment', N'Deposit', N'Salary', N'Withdrawal', N'Subscription', N'Fee', N'Interest', N'Refund')");
        }
    }
}
