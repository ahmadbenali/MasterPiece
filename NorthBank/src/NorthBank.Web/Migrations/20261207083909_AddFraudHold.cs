using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NorthBank.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddFraudHold : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_Type",
                table: "Transactions");

            migrationBuilder.CreateTable(
                name: "AuditLog",
                columns: table => new
                {
                    AuditId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    Action = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EntityId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Details = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLog", x => x.AuditId);
                    table.ForeignKey(
                        name: "FK_AuditLog_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "FraudAlerts",
                columns: table => new
                {
                    AlertId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TransactionId = table.Column<long>(type: "bigint", nullable: false),
                    CombinedRiskScore = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: false),
                    RiskLevel = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Indicators = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Pending"),
                    FlaggedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FraudAlerts", x => x.AlertId);
                    table.CheckConstraint("CK_FraudAlerts_Level", "[RiskLevel] IN (N'Low', N'Medium', N'High', N'Critical')");
                    table.CheckConstraint("CK_FraudAlerts_Status", "[Status] IN (N'Pending', N'InReview', N'Cleared', N'Confirmed', N'FalsePositive')");
                    table.ForeignKey(
                        name: "FK_FraudAlerts_Transactions_TransactionId",
                        column: x => x.TransactionId,
                        principalTable: "Transactions",
                        principalColumn: "TransactionId");
                });

            migrationBuilder.CreateTable(
                name: "FraudModels",
                columns: table => new
                {
                    ModelId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Version = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ModelKind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FraudModels", x => x.ModelId);
                    table.CheckConstraint("CK_FraudModels_Kind", "[ModelKind] IN (N'Classifier', N'LLM')");
                });

            migrationBuilder.CreateTable(
                name: "FraudAssessments",
                columns: table => new
                {
                    AssessmentId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TransactionId = table.Column<long>(type: "bigint", nullable: false),
                    ModelId = table.Column<int>(type: "int", nullable: false),
                    RiskScore = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: false),
                    RiskLevel = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Confidence = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    Reasoning = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Recommendation = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AssessedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FraudAssessments", x => x.AssessmentId);
                    table.CheckConstraint("CK_FraudAssessments_Level", "[RiskLevel] IN (N'Low', N'Medium', N'High', N'Critical')");
                    table.CheckConstraint("CK_FraudAssessments_Risk", "[RiskScore] BETWEEN 0 AND 1");
                    table.ForeignKey(
                        name: "FK_FraudAssessments_FraudModels_ModelId",
                        column: x => x.ModelId,
                        principalTable: "FraudModels",
                        principalColumn: "ModelId");
                    table.ForeignKey(
                        name: "FK_FraudAssessments_Transactions_TransactionId",
                        column: x => x.TransactionId,
                        principalTable: "Transactions",
                        principalColumn: "TransactionId");
                });

            migrationBuilder.CreateTable(
                name: "AssessmentFactors",
                columns: table => new
                {
                    FactorId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AssessmentId = table.Column<long>(type: "bigint", nullable: false),
                    FactorName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Weight = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssessmentFactors", x => x.FactorId);
                    table.ForeignKey(
                        name: "FK_AssessmentFactors_FraudAssessments_AssessmentId",
                        column: x => x.AssessmentId,
                        principalTable: "FraudAssessments",
                        principalColumn: "AssessmentId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "FraudModels",
                columns: new[] { "ModelId", "IsActive", "ModelKind", "Name", "Provider", "Version" },
                values: new object[] { 1, true, "Classifier", "Rules", "NorthBank", "1" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_Type",
                table: "Transactions",
                sql: "[TransactionType] IN (N'Transfer', N'CardPayment', N'Deposit', N'Salary', N'Withdrawal', N'Subscription', N'Fee', N'Interest', N'Refund')");

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentFactors_AssessmentId",
                table: "AssessmentFactors",
                column: "AssessmentId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLog_Entity",
                table: "AuditLog",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLog_UserId",
                table: "AuditLog",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_FraudAlerts_TransactionId",
                table: "FraudAlerts",
                column: "TransactionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FraudAssessments_ModelId",
                table: "FraudAssessments",
                column: "ModelId");

            migrationBuilder.CreateIndex(
                name: "UQ_FraudAssessments",
                table: "FraudAssessments",
                columns: new[] { "TransactionId", "ModelId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_FraudModels",
                table: "FraudModels",
                columns: new[] { "Name", "Version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssessmentFactors");

            migrationBuilder.DropTable(
                name: "AuditLog");

            migrationBuilder.DropTable(
                name: "FraudAlerts");

            migrationBuilder.DropTable(
                name: "FraudAssessments");

            migrationBuilder.DropTable(
                name: "FraudModels");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_Type",
                table: "Transactions");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_Type",
                table: "Transactions",
                sql: "[TransactionType] IN (N'Transfer', N'CardPayment', N'Deposit', N'Salary', N'Withdrawal', N'Subscription', N'Fee', N'Interest')");
        }
    }
}
