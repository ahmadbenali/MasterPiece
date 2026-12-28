using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class TransferHoldTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    // a new destination for every test (an account in another bank) (xUnit makes a new instance per test), so tests never see each other's recipients
    private readonly string Outside = "GB" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8));

    private static TransferDto Form(string destination, decimal amount, string bank = "Other Bank") => new()
    {
        Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)),
        Recipient = "Some Person", Bank = bank, Destination = destination, Amount = amount,
    };

    private async Task<SendResult> Send(int customerId, TransferDto dto)
    {
        await using var db = fixture.NewContext();
        return await new TransferService(db).SendAsync(customerId, dto);
    }

    // only this account's rows: all tests of this class share one database
    private static IQueryable<FraudAssessment> AssessmentsOf(NorthBankDbContext db, int accountId) =>
        db.FraudAssessments.Where(a => db.Transactions.Any(t => t.TransactionId == a.TransactionId && t.AccountId == accountId));

    private static IQueryable<FraudAlert> AlertsOf(NorthBankDbContext db, int accountId) =>
        db.FraudAlerts.Where(a => db.Transactions.Any(t => t.TransactionId == a.TransactionId && t.AccountId == accountId));

    private static Task<decimal> BalanceOf(NorthBankDbContext db, int accountId) =>
        db.Accounts.Where(a => a.AccountId == accountId).Select(a => a.Balance).SingleAsync();

    [Fact]
    public async Task Rules_assessment_keeps_the_raw_numbers_without_names_or_accounts()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);

        await Send(sender.CustomerId, Form(Outside, 2000m));

        await using var db = fixture.NewContext();
        var features = (await AssessmentsOf(db, sender.AccountId).SingleAsync()).Features!;
        using var json = System.Text.Json.JsonDocument.Parse(features);
        Assert.Equal(2000m, json.RootElement.GetProperty("Amount").GetDecimal());
        Assert.True(json.RootElement.GetProperty("NewRecipient").GetBoolean());
        Assert.Equal(1, json.RootElement.GetProperty("TransfersLast10Min").GetInt32());
        Assert.DoesNotContain(Outside, features);
        Assert.DoesNotContain("Some Person", features);
    }

    [Fact]
    public async Task Amount_for_the_manager_is_held_for_a_known_recipient_until_a_manager_approves()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var receiver = await fixture.SeedCustomerAsync(0m);
        Assert.Equal(SendOutcome.Sent, (await Send(sender.CustomerId, Form(receiver.AccountNumber, 10m, "NorthBank"))).Outcome);
        Assert.Equal(SendOutcome.Held, (await Send(sender.CustomerId, Form(receiver.AccountNumber, 2250m, "NorthBank"))).Outcome);

        await using var db = fixture.NewContext();
        var alert = await AlertsOf(db, sender.AccountId).AsNoTracking().SingleAsync();
        Assert.True(alert is { RiskLevel: "High", CombinedRiskScore: < 0.70m });
        Assert.Equal((2740m, 10m), (await BalanceOf(db, sender.AccountId), await BalanceOf(db, receiver.AccountId)));

        var staff = (await fixture.SeedCustomerAsync()).CustomerId;
        Assert.Null(await new CaseService(db).TakeAsync(alert.AlertId, staff));
        var review = new FraudReviewService(db);
        Assert.Contains("Only a manager", await review.ApproveAsync(alert.TransactionId, staff, "Admin", "Checked"));
        Assert.Null(await review.ApproveAsync(alert.TransactionId, staff, "Manager", "Checked"));
        Assert.Equal((2740m, 2260m), (await BalanceOf(db, sender.AccountId), await BalanceOf(db, receiver.AccountId)));
    }

    [Fact]
    public async Task Low_transfer_completes_credits_receiver_and_saves_Rules_assessment()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var receiver = await fixture.SeedCustomerAsync(1000m);

        var result = await Send(sender.CustomerId, Form(receiver.AccountNumber, 50m, "NorthBank"));

        Assert.Equal(SendOutcome.Sent, result.Outcome);
        await using var db = fixture.NewContext();
        Assert.Equal(4950m, await BalanceOf(db, sender.AccountId));
        Assert.Equal(1050m, await BalanceOf(db, receiver.AccountId));
        var debit = await db.Transactions.SingleAsync(t => t.AccountId == sender.AccountId);
        Assert.Equal("Completed", debit.Status);
        Assert.Single(await db.Transactions.Where(t => t.AccountId == receiver.AccountId && t.Direction == "Credit").ToListAsync());
        var assessment = await db.FraudAssessments.Include(a => a.Factors).SingleAsync(a => a.TransactionId == debit.TransactionId);
        Assert.Equal(1, assessment.ModelId);
        Assert.Equal("Low", assessment.RiskLevel);
        Assert.Equal(0.25m, assessment.RiskScore);   // only "new recipient"
        Assert.Single(assessment.Factors);
        Assert.Empty(await db.FraudAlerts.Where(a => a.TransactionId == debit.TransactionId).ToListAsync());
    }

    [Fact]
    public async Task Medium_transfer_completes_and_is_assessed_Medium_without_an_alert()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        await Send(sender.CustomerId, Form("GB11AAAA00000000000001", 10m));
        await Send(sender.CustomerId, Form("GB11AAAA00000000000002", 10m));

        // third transfer in 10 minutes (0.20) to a new recipient (0.25) = 0.45
        var result = await Send(sender.CustomerId, Form("GB11AAAA00000000000003", 10m));

        Assert.Equal(SendOutcome.Sent, result.Outcome);
        await using var db = fixture.NewContext();
        var last = await db.Transactions.Where(t => t.AccountId == sender.AccountId).OrderByDescending(t => t.TransactionId).FirstAsync();
        Assert.Equal("Completed", last.Status);
        Assert.Equal("Medium", (await db.FraudAssessments.SingleAsync(a => a.TransactionId == last.TransactionId)).RiskLevel);
        Assert.Empty(await AlertsOf(db, sender.AccountId).ToListAsync());
    }

    [Fact]
    public async Task High_transfer_debits_sender_only_and_is_OnHold()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var receiver = await fixture.SeedCustomerAsync(1000m);   // higher AccountId than the sender

        // new customer, $2,000: large amount 0.40 + new recipient 0.25 + daily total 0.15 = 0.80
        var result = await Send(sender.CustomerId, Form(receiver.AccountNumber, 2000m, "NorthBank"));

        Assert.Equal(SendOutcome.Held, result.Outcome);
        await AssertHeldNotCredited(sender, receiver);
    }

    [Fact]
    public async Task High_transfer_to_a_receiver_with_a_lower_AccountId_is_also_not_credited()
    {
        var receiver = await fixture.SeedCustomerAsync(1000m);   // created first = lower AccountId
        var sender = await fixture.SeedCustomerAsync(5000m);

        var result = await Send(sender.CustomerId, Form(receiver.AccountNumber, 2000m, "NorthBank"));

        Assert.Equal(SendOutcome.Held, result.Outcome);
        await AssertHeldNotCredited(sender, receiver);
    }

    private async Task AssertHeldNotCredited(Account sender, Account receiver)
    {
        await using var db = fixture.NewContext();
        Assert.Equal(3000m, await BalanceOf(db, sender.AccountId));
        Assert.Equal(1000m, await BalanceOf(db, receiver.AccountId));
        var debit = await db.Transactions.SingleAsync(t => t.AccountId == sender.AccountId);
        Assert.Equal("OnHold", debit.Status);
        Assert.Null(debit.CompletedAt);
        Assert.Empty(await db.Transactions.Where(t => t.AccountId == receiver.AccountId).ToListAsync());
        var alert = await db.FraudAlerts.SingleAsync(a => a.TransactionId == debit.TransactionId);
        Assert.Equal("Pending", alert.Status);
        Assert.Equal("High", alert.RiskLevel);
        Assert.Contains("NewRecipient", alert.Indicators);
        var assessment = await db.FraudAssessments.Include(a => a.Factors).SingleAsync(a => a.TransactionId == debit.TransactionId);
        Assert.Equal(3, assessment.Factors.Count);
    }

    [Fact]
    public async Task High_transfer_to_an_outside_bank_is_held()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);

        var result = await Send(sender.CustomerId, Form(Outside, 2000m));

        Assert.Equal(SendOutcome.Held, result.Outcome);
        await using var db = fixture.NewContext();
        Assert.Equal(3000m, await BalanceOf(db, sender.AccountId));
        var debit = await db.Transactions.SingleAsync(t => t.AccountId == sender.AccountId);
        Assert.Equal("OnHold", debit.Status);
        Assert.Equal("SWIFT", debit.Rail);
    }

    [Fact]
    public async Task Held_amount_counts_toward_the_daily_limit_but_Blocked_does_not()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);   // daily limit 2,500
        await Send(sender.CustomerId, Form(Outside, 2000m));    // held

        var tooMuch = await Send(sender.CustomerId, Form(Outside, 600m));
        Assert.Equal(SendOutcome.Refused, tooMuch.Outcome);
        Assert.Contains("daily limit", tooMuch.Error);

        await using (var db = fixture.NewContext())
            await db.Transactions.Where(t => t.AccountId == sender.AccountId)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, "Blocked"));

        var afterReject = await Send(sender.CustomerId, Form(Outside, 600m));
        Assert.Equal(SendOutcome.Sent, afterReject.Outcome);
    }

    [Fact]
    public async Task Retrying_a_rejected_destination_is_still_held()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        await Send(sender.CustomerId, Form(Outside, 2000m));   // held
        await using (var db = fixture.NewContext())
        {
            var id = await db.Transactions.Where(t => t.AccountId == sender.AccountId).Select(t => t.TransactionId).SingleAsync();
            Assert.Null(await new FraudReviewService(db).RejectAsync(id, sender.CustomerId, "Manager", "Checked"));
        }

        // the same $2,000 to the same destination must not slip through as "not a new recipient"
        var retry = await Send(sender.CustomerId, Form(Outside, 2000m));

        Assert.Equal(SendOutcome.Held, retry.Outcome);
    }

    [Fact]
    public async Task Rejected_tries_count_as_fast_transfers()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        await Send(sender.CustomerId, Form(Outside + "A", 10m));
        await Send(sender.CustomerId, Form(Outside + "B", 10m));
        await using (var db = fixture.NewContext())
            await db.Transactions.Where(t => t.AccountId == sender.AccountId)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, "Blocked"));   // both tries were rejected

        await Send(sender.CustomerId, Form(Outside + "C", 10m));

        await using var check = fixture.NewContext();
        var last = await check.Transactions.Where(t => t.AccountId == sender.AccountId).OrderByDescending(t => t.TransactionId).FirstAsync();
        var factors = await check.AssessmentFactors.Where(f => check.FraudAssessments.Any(a => a.AssessmentId == f.AssessmentId && a.TransactionId == last.TransactionId))
            .Select(f => f.FactorName).ToListAsync();
        Assert.Contains("ManyTransfersFast", factors);
    }

    [Fact]
    public async Task Failed_logins_and_other_customers_feed_the_score()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        await using (var db = fixture.NewContext())
        {
            for (var i = 0; i < 3; i++)
            {
                db.LoginSessions.Add(new LoginSession { UserId = sender.CustomerId, IsSuccessful = false, StartedAt = DateTime.UtcNow });
                var other = await fixture.SeedCustomerAsync();
                db.Beneficiaries.Add(new Beneficiary
                {
                    CustomerId = other.CustomerId, FullName = "X", AccountOrIban = Outside, CreatedAt = DateTime.UtcNow,
                });
            }
            await db.SaveChangesAsync();
        }

        // wrong passwords 0.15 + popular new recipient 0.25 + new recipient 0.25 = 0.65
        var result = await Send(sender.CustomerId, Form(Outside, 50m));

        Assert.Equal(SendOutcome.Sent, result.Outcome);
        await using var check = fixture.NewContext();
        var assessment = await AssessmentsOf(check, sender.AccountId).Include(a => a.Factors).SingleAsync();
        Assert.Equal("Medium", assessment.RiskLevel);
        Assert.Equal(0.65m, assessment.RiskScore);
    }

    [Fact]
    public async Task Refused_transfer_leaves_no_assessment_alert_or_money_change()
    {
        var sender = await fixture.SeedCustomerAsync(100m);

        var result = await Send(sender.CustomerId, Form(Outside, 5000m));

        Assert.Equal(SendOutcome.Refused, result.Outcome);
        await using var db = fixture.NewContext();
        Assert.Equal(100m, await BalanceOf(db, sender.AccountId));
        Assert.Empty(await db.Transactions.Where(t => t.AccountId == sender.AccountId).ToListAsync());
        Assert.Empty(await AssessmentsOf(db, sender.AccountId).ToListAsync());
    }

    [Fact]
    public async Task Same_reference_twice_is_sent_once()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var form = Form(Outside, 50m);

        var first = await Send(sender.CustomerId, form);
        var second = await Send(sender.CustomerId, form);

        Assert.Equal(SendOutcome.Sent, first.Outcome);
        Assert.Equal(SendOutcome.Refused, second.Outcome);
        await using var db = fixture.NewContext();
        Assert.Equal(4950m, await BalanceOf(db, sender.AccountId));
        Assert.Single(await AssessmentsOf(db, sender.AccountId).ToListAsync());
    }
}
