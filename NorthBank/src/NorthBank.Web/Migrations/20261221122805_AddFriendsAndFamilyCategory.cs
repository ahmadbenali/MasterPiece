using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NorthBank.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddFriendsAndFamilyCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "SpendingCategories",
                columns: new[] { "CategoryId", "Name" },
                values: new object[] { 8, "Friends & family" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "SpendingCategories",
                keyColumn: "CategoryId",
                keyValue: 8);
        }
    }
}
