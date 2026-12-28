using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class AdminCaseTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private async Task<long> Send(Account from, Account to, decimal amount)
    {
        await using var db = fixture.NewContext();
        var reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
        await new TransferService(db).SendAsync(from.CustomerId, new TransferDto
        {
            Reference = reference, Recipient = "Some Person", Bank = "NorthBank", Destination = to.AccountNumber, Amount = amount,
        });
        return await db.Transactions.Where(t => t.TransactionRef == reference).Select(t => t.TransactionId).SingleAsync();
    }

    private async Task<TransferCaseDto?> Case(long id)
    {
        await using var db = fixture.NewContext();
        return await new FraudReviewService(db).GetCaseAsync(id);
    }

    [Fact]
    public async Task Case_has_the_transfer_its_score_logins_opinions_and_decision()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var receiver = await fixture.SeedCustomerAsync(0m);
        await using (var db = fixture.NewContext())
        {
            var now = DateTime.UtcNow;
            db.LoginSessions.AddRange(
                new LoginSession { UserId = sender.CustomerId, StartedAt = now.AddHours(-1), IsSuccessful = true },
                new LoginSession { UserId = sender.CustomerId, StartedAt = now.AddHours(-2), IsSuccessful = false },
                new LoginSession { UserId = sender.CustomerId, StartedAt = now.AddDays(-2), IsSuccessful = true },       // too old
                new LoginSession { UserId = receiver.CustomerId, StartedAt = now.AddHours(-1), IsSuccessful = true });   // someone else
            await db.SaveChangesAsync();
        }
        var id = await Send(sender, receiver, 2000m);
        await using (var db = fixture.NewContext())
        {
            db.FraudAssessments.Add(new FraudAssessment
            {
                TransactionId = id, ModelId = 2, RiskScore = 0.5m, RiskLevel = "Medium", Reasoning = "new recipient", AssessedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        var open = (await Case(id))!;
        Assert.Equal("OnHold", open.Status);
        Assert.Equal(sender.AccountNumber, open.SenderAccount);
        Assert.Equal(receiver.AccountNumber, open.RecipientAccount);
        Assert.Equal("High", open.Level);
        Assert.Equal(open.Score, open.Factors.Sum(f => f.Weight));
        Assert.Equal(2000m, open.Facts!.Amount);
        Assert.Equal([false, true], open.Logins.Select(l => l.IsSuccessful));   // oldest first
        Assert.Equal("new recipient", Assert.Single(open.Opinions).Reasoning);
        Assert.Null(open.DecidedBy);

        await using (var db = fixture.NewContext())
            Assert.Null(await new FraudReviewService(db).RejectAsync(id, receiver.CustomerId, "Manager", "Checked"));

        var closed = (await Case(id))!;
        Assert.Equal("Blocked", closed.Status);
        Assert.Equal("Test Person", closed.DecidedBy);
        Assert.NotNull(closed.DecidedAt);
    }

    [Fact]
    public async Task Case_is_only_for_sent_transfers()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var receiver = await fixture.SeedCustomerAsync(0m);
        var id = await Send(sender, receiver, 10m);
        await using var db = fixture.NewContext();
        var credit = await db.Transactions.Where(t => t.AccountId == receiver.AccountId).Select(t => t.TransactionId).SingleAsync();

        Assert.NotNull(await Case(id));
        Assert.Null(await Case(credit));   // the receiver's row of the same transfer
        Assert.Null(await Case(-1));
        Assert.IsType<NotFoundResult>(await new AdminController(new FraudReviewService(db), null!, null!, null!, null!, null!, null!, null!, null!, null!).Investigation(-1));
    }

    [Fact]
    public async Task Queue_goes_through_the_held_transfers_from_highest_risk_to_lowest()
    {
        var ids = new List<long>();
        for (var i = 0; i < 3; i++)
            ids.Add(await Send(await fixture.SeedCustomerAsync(5000m), await fixture.SeedCustomerAsync(0m), 2000m));
        await using (var db = fixture.NewContext())   // the last one sent is the riskiest
            await db.FraudAssessments.Where(a => a.TransactionId == ids[2]).ExecuteUpdateAsync(s => s.SetProperty(a => a.RiskScore, 1m));

        Assert.Equal(new CaseQueueDto(1, 3, null, ids[0]), (await Case(ids[2]))!.Queue);
        Assert.Equal(new CaseQueueDto(2, 3, ids[2], ids[1]), (await Case(ids[0]))!.Queue);
        Assert.Equal(new CaseQueueDto(3, 3, ids[0], null), (await Case(ids[1]))!.Queue);

        await using (var db = fixture.NewContext())
            Assert.Null(await new FraudReviewService(db).RejectAsync(ids[0], 1, "Manager", "Checked"));
        Assert.Null((await Case(ids[0]))!.Queue);   // decided: no longer in the queue
        Assert.Equal(new CaseQueueDto(2, 2, ids[2], null), (await Case(ids[1]))!.Queue);

        await using (var db = fixture.NewContext())   // the list to choose from: on hold first (newest first), then the decided one
        {
            await db.Transactions.Where(t => t.TransactionId == ids[0]).ExecuteUpdateAsync(s => s.SetProperty(t => t.CreatedAt, DateTime.UtcNow.AddMinutes(1)));
            var list = (await new FraudReviewService(db).GetCaseListAsync(100)).Select(c => c.TransactionId).Where(ids.Contains);
            Assert.Equal([ids[2], ids[1], ids[0]], list);
        }
    }
}
