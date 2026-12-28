using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class FraudReviewTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    // a new destination for every test (xUnit makes a new instance per test), so tests never see each other's recipients
    private readonly string Outside = "GB" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8));

    private static TransferDto Form(string destination, decimal amount, string bank) => new()
    {
        Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)),
        Recipient = "Some Person", Bank = bank, Destination = destination, Amount = amount,
    };

    // a $2,000 first transfer to a new recipient scores 0.80 = High = held; returns the held transaction id
    private async Task<long> Hold(Account sender, string destination, string bank)
    {
        await using var db = fixture.NewContext();
        var result = await new TransferService(db).SendAsync(sender.CustomerId, Form(destination, 2000m, bank));
        Assert.Equal(SendOutcome.Held, result.Outcome);
        return await db.Transactions.Where(t => t.AccountId == sender.AccountId).Select(t => t.TransactionId).SingleAsync();
    }

    private async Task<string?> Approve(long id, int reviewer)
    {
        await using var db = fixture.NewContext();
        var caseId = await db.FraudAlerts.Where(a => a.TransactionId == id).Select(a => a.AlertId).SingleOrDefaultAsync();
        await new CaseService(db).TakeAsync(caseId, reviewer);   // an agent must take the case first
        return await new FraudReviewService(db).ApproveAsync(id, reviewer, "Admin", "Checked");
    }

    private async Task<string?> Reject(long id, int reviewer)
    {
        await using var db = fixture.NewContext();
        return await new FraudReviewService(db).RejectAsync(id, reviewer, "Manager", "Checked");
    }

    // balance = opening + credits - debits, ignoring Failed and Cancelled rows
    private async Task AssertLedger(Account account, decimal opening)
    {
        await using var db = fixture.NewContext();
        var rows = await db.Transactions.Where(t => t.AccountId == account.AccountId && t.Status != "Failed" && t.Status != "Cancelled")
            .ToListAsync();
        var expected = opening + rows.Where(t => t.Direction == "Credit").Sum(t => t.Amount) - rows.Where(t => t.Direction == "Debit").Sum(t => t.Amount);
        Assert.Equal(expected, await db.Accounts.Where(a => a.AccountId == account.AccountId).Select(a => a.Balance).SingleAsync());
    }

    private async Task<decimal> Balance(Account a)
    {
        await using var db = fixture.NewContext();
        return await db.Accounts.Where(x => x.AccountId == a.AccountId).Select(x => x.Balance).SingleAsync();
    }

    [Fact]
    public async Task Approve_credits_receiver_once_completes_sender_row_clears_alert_and_writes_audit()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var receiver = await fixture.SeedCustomerAsync(1000m);
        var id = await Hold(sender, receiver.AccountNumber, "NorthBank");

        Assert.Null(await Approve(id, sender.CustomerId));

        Assert.Equal(3000m, await Balance(sender));
        Assert.Equal(3000m, await Balance(receiver));
        await using var db = fixture.NewContext();
        var debit = await db.Transactions.SingleAsync(t => t.TransactionId == id);
        Assert.Equal("Completed", debit.Status);
        Assert.NotNull(debit.CompletedAt);
        var credit = await db.Transactions.SingleAsync(t => t.AccountId == receiver.AccountId);
        Assert.Equal("Credit", credit.Direction);
        Assert.Equal(2000m, credit.Amount);
        Assert.Equal("Cleared", (await db.FraudAlerts.SingleAsync(a => a.TransactionId == id)).Status);
        var audit = await db.AuditLogs.SingleAsync(a => a.EntityId == id.ToString() && a.Action != "TakeCase");
        Assert.Equal("ApproveTransfer", audit.Action);
        Assert.Equal(sender.CustomerId, audit.UserId);
        Assert.Contains("Admin", audit.Details);
        await AssertLedger(sender, 5000m);
        await AssertLedger(receiver, 1000m);
    }

    [Fact]
    public async Task Approve_outside_bank_has_no_credit_row()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var id = await Hold(sender, Outside, "Other Bank");

        Assert.Null(await Approve(id, sender.CustomerId));

        await using var db = fixture.NewContext();
        Assert.Equal("Completed", (await db.Transactions.SingleAsync(t => t.TransactionId == id)).Status);
        Assert.Single(await db.Transactions.Where(t => t.AccountId == sender.AccountId).ToListAsync());
        Assert.Equal(3000m, await Balance(sender));
        await AssertLedger(sender, 5000m);
    }

    [Fact]
    public async Task Approve_when_receiver_frozen_fails_and_stays_OnHold()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var receiver = await fixture.SeedCustomerAsync(1000m);
        var id = await Hold(sender, receiver.AccountNumber, "NorthBank");
        await using (var db = fixture.NewContext())
            await db.Accounts.Where(a => a.AccountId == receiver.AccountId).ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, "Frozen"));

        var error = await Approve(id, sender.CustomerId);

        Assert.Contains("cannot receive", error);
        await using var check = fixture.NewContext();
        Assert.Equal("OnHold", (await check.Transactions.SingleAsync(t => t.TransactionId == id)).Status);
        Assert.Equal(1000m, await Balance(receiver));
        Assert.Empty(await check.Transactions.Where(t => t.AccountId == receiver.AccountId).ToListAsync());
        Assert.Equal("Pending", (await check.FraudAlerts.SingleAsync(a => a.TransactionId == id)).Status);
        Assert.Empty(await check.AuditLogs.Where(a => a.EntityId == id.ToString() && a.Action != "TakeCase").ToListAsync());
    }

    [Fact]
    public async Task Reject_refunds_sender_with_Refund_row_marks_Blocked_confirms_alert_and_writes_audit()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var receiver = await fixture.SeedCustomerAsync(1000m);
        var id = await Hold(sender, receiver.AccountNumber, "NorthBank");

        Assert.Null(await Reject(id, sender.CustomerId));

        Assert.Equal(5000m, await Balance(sender));
        Assert.Equal(1000m, await Balance(receiver));
        await using var db = fixture.NewContext();
        var debit = await db.Transactions.SingleAsync(t => t.TransactionId == id);
        Assert.Equal("Blocked", debit.Status);
        var refund = await db.Transactions.SingleAsync(t => t.AccountId == sender.AccountId && t.TransactionType == "Refund");
        Assert.Equal("Credit", refund.Direction);
        Assert.Equal(2000m, refund.Amount);
        Assert.Equal("RV-" + debit.TransactionRef[3..], refund.TransactionRef);
        Assert.Equal("Confirmed", (await db.FraudAlerts.SingleAsync(a => a.TransactionId == id)).Status);
        Assert.Equal("RejectTransfer", (await db.AuditLogs.SingleAsync(a => a.EntityId == id.ToString() && a.Action != "TakeCase")).Action);
        await AssertLedger(sender, 5000m);
    }

    [Fact]
    public async Task Reject_refunds_even_when_sender_account_is_frozen()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var id = await Hold(sender, Outside, "Other Bank");
        await using (var db = fixture.NewContext())
            await db.Accounts.Where(a => a.AccountId == sender.AccountId).ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, "Frozen"));

        Assert.Null(await Reject(id, sender.CustomerId));

        Assert.Equal(5000m, await Balance(sender));
    }

    [Fact]
    public async Task Second_decision_on_the_same_transfer_does_nothing()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var id = await Hold(sender, Outside, "Other Bank");
        Assert.Null(await Approve(id, sender.CustomerId));

        Assert.NotNull(await Approve(id, sender.CustomerId));
        Assert.NotNull(await Reject(id, sender.CustomerId));

        Assert.Equal(3000m, await Balance(sender));
        await using var db = fixture.NewContext();
        Assert.Single(await db.AuditLogs.Where(a => a.EntityId == id.ToString() && a.Action != "TakeCase").ToListAsync());
        await AssertLedger(sender, 5000m);
    }

    [Fact]
    public async Task Concurrent_approve_and_reject_exactly_one_wins()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var receiver = await fixture.SeedCustomerAsync(1000m);
        var id = await Hold(sender, receiver.AccountNumber, "NorthBank");

        var results = await Task.WhenAll(Approve(id, sender.CustomerId), Reject(id, sender.CustomerId));

        Assert.Equal(1, results.Count(r => r is null));
        await AssertLedger(sender, 5000m);
        await AssertLedger(receiver, 1000m);
        var s = await Balance(sender);
        var r = await Balance(receiver);
        Assert.True((s == 3000m && r == 3000m) || (s == 5000m && r == 1000m), $"sender {s}, receiver {r}");
    }

    [Fact]
    public async Task Unknown_or_not_held_id_returns_a_message()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);

        Assert.NotNull(await Approve(999_999_999, sender.CustomerId));
        Assert.NotNull(await Reject(999_999_999, sender.CustomerId));
    }

    [Fact]
    public async Task GetHeld_lists_llm_opinions_in_model_order_and_none_when_there_are_none()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var id = await Hold(sender, Outside, "Other Bank");
        await using (var seed = fixture.NewContext())
        {
            foreach (var (modelId, level) in new[] { (4, "Low"), (2, "High") })   // saved out of order on purpose
                seed.FraudAssessments.Add(new FraudAssessment { TransactionId = id, ModelId = modelId, RiskScore = 0.5m, RiskLevel = level, Reasoning = $"<b>why {modelId}</b>", AssessedAt = DateTime.UtcNow });
            await seed.SaveChangesAsync();
        }

        await using var db = fixture.NewContext();
        var held = (await new FraudReviewService(db).GetHeldAsync()).Single(h => h.TransactionId == id);

        Assert.Equal([2, 4], held.Opinions.Select(o => o.ModelName == "allam-2-7b" ? 2 : 4));
        Assert.Equal("High", held.Opinions[0].Level);
        Assert.Equal("<b>why 2</b>", held.Opinions[0].Reasoning);   // stored as plain text; the view encodes it
        Assert.Equal("Low", held.Opinions[1].Level);

        var other = await fixture.SeedCustomerAsync(5000m);
        var otherId = await Hold(other, Outside + "X", "Other Bank");
        Assert.Empty((await new FraudReviewService(db).GetHeldAsync()).Single(h => h.TransactionId == otherId).Opinions);
    }

    [Fact]
    public void Held_view_never_uses_Html_Raw()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "src", "NorthBank.Web", "Views"))) dir = Path.GetDirectoryName(dir);
        var view = File.ReadAllText(Path.Combine(dir!, "src", "NorthBank.Web", "Views", "Admin", "Held.cshtml"));
        Assert.DoesNotContain("Html.Raw", view);
    }

    [Fact]
    public async Task GetHeld_lists_the_held_transfer_with_score_and_reasons()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var id = await Hold(sender, Outside, "Other Bank");

        await using var db = fixture.NewContext();
        var list = await new FraudReviewService(db).GetHeldAsync();

        var item = Assert.Single(list, x => x.TransactionId == id);
        Assert.Equal("Test Person", item.SenderName);
        Assert.Equal(2000m, item.Amount);
        Assert.Equal(0.80m, item.Score);
        Assert.Equal("High", item.Level);
        Assert.Contains("NewRecipient", item.Reasons);
    }
}
