using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NorthBank.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddAssessmentFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Features",
                table: "FraudAssessments",
                type: "nvarchar(600)",
                maxLength: 600,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Features",
                table: "FraudAssessments");
        }
    }
}
