using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NorthBank.Web.Migrations
{
    /// <inheritdoc />
    public partial class CompanyAccountNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AccountNumber",
                table: "SubscriptionPlans",
                type: "nvarchar(34)",
                maxLength: 34,
                nullable: false,
                defaultValue: "");

            // every company keeps the account it is paid to now
            migrationBuilder.Sql("UPDATE p SET AccountNumber = a.AccountNumber FROM SubscriptionPlans p JOIN Accounts a ON a.AccountId = p.AccountId");

            migrationBuilder.DropForeignKey(
                name: "FK_SubscriptionPlans_Accounts_AccountId",
                table: "SubscriptionPlans");

            migrationBuilder.DropIndex(
                name: "IX_SubscriptionPlans_AccountId",
                table: "SubscriptionPlans");

            migrationBuilder.DropColumn(
                name: "AccountId",
                table: "SubscriptionPlans");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AccountId",
                table: "SubscriptionPlans",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // a company at another bank has no AccountId, so it stays 0 and the foreign key below refuses to go back
            migrationBuilder.Sql("UPDATE p SET AccountId = a.AccountId FROM SubscriptionPlans p JOIN Accounts a ON a.AccountNumber = p.AccountNumber");

            migrationBuilder.DropColumn(
                name: "AccountNumber",
                table: "SubscriptionPlans");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPlans_AccountId",
                table: "SubscriptionPlans",
                column: "AccountId");

            migrationBuilder.AddForeignKey(
                name: "FK_SubscriptionPlans_Accounts_AccountId",
                table: "SubscriptionPlans",
                column: "AccountId",
                principalTable: "Accounts",
                principalColumn: "AccountId");
        }
    }
}
