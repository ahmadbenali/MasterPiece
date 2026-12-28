using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class AdminReportTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private async Task<long> Send(decimal amount)
    {
        var from = await fixture.SeedCustomerAsync(5000m);
        var to = await fixture.SeedCustomerAsync(0m);
        var reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
        await using var db = fixture.NewContext();
        await new TransferService(db).SendAsync(from.CustomerId, new TransferDto
        {
            Reference = reference, Recipient = "Some Person", Bank = "NorthBank", Destination = to.AccountNumber, Amount = amount,
        });
        return await db.Transactions.Where(t => t.TransactionRef == reference).Select(t => t.TransactionId).SingleAsync();
    }

    // one test, because the numbers count the whole database
    [Fact]
    public async Task Report_counts_flags_and_compares_models_with_what_staff_decided()
    {
        await using (var empty = fixture.NewContext())
        {
            var none = await new FraudReviewService(empty).GetReportAsync();
            Assert.Equal((0, 0), (none.Scored, none.Flagged));
            Assert.Equal(4, none.Models.Count);
        }

        var staff = await fixture.SeedCustomerAsync();
        var fraud = await Send(2000m);
        var falseAlarm = await Send(2000m);
        await Send(2000m);   // still waiting
        await Send(10m);     // Low
        await using (var db = fixture.NewContext())
        {
            await db.Users.Where(u => u.UserId == staff.CustomerId).ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, "Manager"));
            var customer = await db.Users.Where(u => u.Role == "Customer").Select(u => u.UserId).FirstAsync();
            db.AuditLogs.Add(new AuditLog { UserId = customer, Action = "ChangePin", EntityType = "Customer", EntityId = customer.ToString(), CreatedAt = DateTime.UtcNow });   // not a staff action
            foreach (var (id, level) in new[] { (fraud, "High"), (falseAlarm, "High") })   // right once, wrong once
                db.FraudAssessments.Add(new FraudAssessment { TransactionId = id, ModelId = 2, RiskScore = 0.8m, RiskLevel = level, AssessedAt = DateTime.UtcNow });
            foreach (var (id, level) in new[] { (fraud, "Medium"), (falseAlarm, "Low") })  // right twice
                db.FraudAssessments.Add(new FraudAssessment { TransactionId = id, ModelId = 3, RiskScore = 0.4m, RiskLevel = level, AssessedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
            var review = new FraudReviewService(db);
            Assert.Null(await review.RejectAsync(fraud, staff.CustomerId, "Manager", "Checked"));
            Assert.Null(await review.ApproveAsync(falseAlarm, staff.CustomerId, "Manager", "Checked"));
            // this one was sent ten days ago
            await db.Transactions.Where(t => t.TransactionId == fraud)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.CreatedAt, t => t.CreatedAt.AddDays(-10)));
        }

        await using var read = fixture.NewContext();
        var r = await new FraudReviewService(read).GetReportAsync();

        Assert.Equal((4, 3, 1, 1, 1), (r.Scored, r.Flagged, r.Fraud, r.FalseAlarms, r.Waiting));
        Assert.Equal([(0, 0, 0), (0, 0, 0), (1, 1, 0), (2, 0, 1)], r.Weeks.Select(w => (w.Flagged, w.Fraud, w.FalseAlarms)));
        Assert.Equal([(4, 3, 2, 1), (2, 2, 2, 1), (2, 1, 2, 2), (0, 0, 0, 0)],
            r.Models.Select(m => (m.Scored, m.Flagged, m.Decided, m.Agreed)));
        Assert.Equal(["ApproveTransfer", "RejectTransfer"], r.Actions.Select(a => a.Action));   // newest first
    }

    [Fact]
    public void Csv_quotes_text_and_never_starts_a_formula()
    {
        var csv = FlaggedCsv.Build([new HeldTransferDto(7, new DateTime(2026, 12, 21, 8, 5, 0), "Ali \"A\", Omar", "=1+1", 1234.5m, 0.8m, "High",
            "NewRecipient, LargeAmount", [], "OnHold")]);

        Assert.Equal("Id,Time (UTC),Sender,Recipient,Amount,Score,Level,Reasons,Status\r\n" +
            "7,2026-12-21 08:05,\"Ali \"\"A\"\", Omar\",\"'=1+1\",1234.50,0.80,\"High\",\"NewRecipient, LargeAmount\",\"OnHold\"\r\n", csv);
    }
}
