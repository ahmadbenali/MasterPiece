using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NorthBank.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddAtms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Atms",
                columns: table => new
                {
                    AtmId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Area = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    IsBranch = table.Column<bool>(type: "bit", nullable: false),
                    OpensAt = table.Column<TimeOnly>(type: "time", nullable: true),
                    ClosesAt = table.Column<TimeOnly>(type: "time", nullable: true),
                    ClosedOnWeekend = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atms", x => x.AtmId);
                    table.CheckConstraint("CK_Atms_Hours", "([OpensAt] IS NULL AND [ClosesAt] IS NULL) OR ([OpensAt] IS NOT NULL AND [ClosesAt] IS NOT NULL AND [OpensAt] < [ClosesAt])");
                });

            migrationBuilder.InsertData(
                table: "Atms",
                columns: new[] { "AtmId", "Area", "City", "ClosedOnWeekend", "ClosesAt", "IsBranch", "Latitude", "Longitude", "Name", "OpensAt" },
                values: new object[,]
                {
                    { 1, "Downtown", "Amman", true, new TimeOnly(15, 0, 0), true, 31.951600m, 35.934000m, "Central branch", new TimeOnly(8, 30, 0) },
                    { 2, "Abdali", "Amman", false, null, false, 31.963700m, 35.906600m, "Abdali Boulevard", null },
                    { 3, "Sweifieh", "Amman", true, new TimeOnly(15, 0, 0), true, 31.958300m, 35.861400m, "Sweifieh branch", new TimeOnly(8, 30, 0) },
                    { 4, "Airport", "Amman", false, null, false, 31.722600m, 35.993200m, "Queen Alia Airport", null },
                    { 5, "University area", "Irbid", true, new TimeOnly(15, 0, 0), true, 32.536600m, 35.855300m, "University branch", new TimeOnly(8, 30, 0) },
                    { 6, "City centre", "Zarqa", false, new TimeOnly(22, 0, 0), false, 32.072800m, 36.088000m, "Zarqa city centre", new TimeOnly(10, 0, 0) },
                    { 7, "City centre", "Salt", false, new TimeOnly(22, 0, 0), false, 32.039200m, 35.727200m, "Salt city centre", new TimeOnly(10, 0, 0) },
                    { 8, "City centre", "Aqaba", false, null, false, 29.532000m, 35.006300m, "Aqaba beach road", null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Atms");
        }
    }
}
