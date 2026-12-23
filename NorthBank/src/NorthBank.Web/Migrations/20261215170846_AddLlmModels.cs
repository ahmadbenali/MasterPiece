using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NorthBank.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddLlmModels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "FraudModels",
                columns: new[] { "ModelId", "IsActive", "ModelKind", "Name", "Provider", "Version" },
                values: new object[,]
                {
                    { 2, true, "LLM", "allam-2-7b", "Groq", "1" },
                    { 3, true, "LLM", "openai/gpt-oss-120b", "Groq", "1" },
                    { 4, true, "LLM", "qwen/qwen3.8-27b", "Groq", "1" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "FraudModels",
                keyColumn: "ModelId",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "FraudModels",
                keyColumn: "ModelId",
                keyValue: 3);

            migrationBuilder.DeleteData(
                table: "FraudModels",
                keyColumn: "ModelId",
                keyValue: 4);
        }
    }
}
