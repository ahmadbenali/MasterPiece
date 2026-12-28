using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NorthBank.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Accounts_Type",
                table: "Accounts");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Accounts_Type",
                table: "Accounts",
                sql: "[AccountType] IN (N'Checking', N'Savings', N'Company')");

            // the demo companies of Program.cs; the account number stays, because subscribers already paid to it
            migrationBuilder.Sql("""
                UPDATE a SET AccountType = N'Company' FROM Accounts a JOIN Users u ON u.UserId = a.CustomerId
                WHERE u.Email IN (N'streaming@northbank.test', N'cloud@northbank.test', N'fitness@northbank.test')
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Accounts_Type",
                table: "Accounts");

            migrationBuilder.Sql("UPDATE Accounts SET AccountType = N'Checking' WHERE AccountType = N'Company'");   // the old rule refuses Company

            migrationBuilder.AddCheckConstraint(
                name: "CK_Accounts_Type",
                table: "Accounts",
                sql: "[AccountType] IN (N'Checking', N'Savings')");
        }
    }
}
