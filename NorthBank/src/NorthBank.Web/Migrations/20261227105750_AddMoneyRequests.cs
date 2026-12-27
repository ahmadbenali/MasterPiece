using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NorthBank.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddMoneyRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MoneyRequests",
                columns: table => new
                {
                    MoneyRequestId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequesterId = table.Column<int>(type: "int", nullable: false),
                    PayerId = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TransactionRef = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    AnsweredAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MoneyRequests", x => x.MoneyRequestId);
                    table.CheckConstraint("CK_MoneyRequests_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_MoneyRequests_Status", "[Status] IN (N'Pending', N'Accepted', N'Declined', N'Cancelled')");
                    table.CheckConstraint("CK_MoneyRequests_TwoPeople", "[RequesterId] <> [PayerId]");
                    table.ForeignKey(
                        name: "FK_MoneyRequests_Customers_PayerId",
                        column: x => x.PayerId,
                        principalTable: "Customers",
                        principalColumn: "CustomerId");
                    table.ForeignKey(
                        name: "FK_MoneyRequests_Customers_RequesterId",
                        column: x => x.RequesterId,
                        principalTable: "Customers",
                        principalColumn: "CustomerId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_MoneyRequests_PayerId",
                table: "MoneyRequests",
                column: "PayerId");

            migrationBuilder.CreateIndex(
                name: "IX_MoneyRequests_TransactionRef",
                table: "MoneyRequests",
                column: "TransactionRef",
                unique: true,
                filter: "[TransactionRef] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_MoneyRequests_OneWaiting",
                table: "MoneyRequests",
                columns: new[] { "RequesterId", "PayerId" },
                unique: true,
                filter: "[Status] = N'Pending'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MoneyRequests");
        }
    }
}
