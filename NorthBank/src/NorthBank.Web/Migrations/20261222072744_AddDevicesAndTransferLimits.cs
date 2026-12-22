using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NorthBank.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddDevicesAndTransferLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DeviceName",
                table: "LoginSessions",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EndedAt",
                table: "LoginSessions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastSeenAt",
                table: "LoginSessions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TransferLimits",
                columns: table => new
                {
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    DailyLimit = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PerTransferLimit = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransferLimits", x => x.CustomerId);
                    table.CheckConstraint("CK_TransferLimits", "[PerTransferLimit] > 0 AND [PerTransferLimit] <= [DailyLimit]");
                    table.ForeignKey(
                        name: "FK_TransferLimits_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "CustomerId");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TransferLimits");

            migrationBuilder.DropColumn(
                name: "DeviceName",
                table: "LoginSessions");

            migrationBuilder.DropColumn(
                name: "EndedAt",
                table: "LoginSessions");

            migrationBuilder.DropColumn(
                name: "LastSeenAt",
                table: "LoginSessions");
        }
    }
}
