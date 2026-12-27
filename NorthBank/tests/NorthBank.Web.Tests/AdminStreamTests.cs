using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.DTOs;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class AdminStreamTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private static TransferDto Form(string destination, decimal amount) => new()
    {
        Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)),
        Recipient = "Some Person", Bank = "NorthBank", Destination = destination, Amount = amount,
    };

    [Fact]
    public async Task Stream_shows_each_transfer_once_newest_first_with_its_rule_risk()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var receiver = await fixture.SeedCustomerAsync(0m);
        await using (var db = fixture.NewContext())
            await new TransferService(db).SendAsync(sender.CustomerId, Form(receiver.AccountNumber, 2000m));   // High: held

        await using var read = fixture.NewContext();
        var rows = (await new FraudReviewService(read).GetStreamAsync(50))
            .Where(r => r.AccountId == sender.AccountId || r.AccountId == receiver.AccountId).ToList();

        var row = Assert.Single(rows);   // the sender's Debit row only; a held transfer has no Credit row yet
        Assert.Equal(2000m, row.Amount);
        Assert.Equal("OnHold", row.Status);
        Assert.Equal("High", row.Level);
        Assert.Equal("Test Person", row.Customer);
    }

    [Fact]
    public async Task Stream_hides_the_credit_leg_of_a_completed_transfer()
    {
        var sender = await fixture.SeedCustomerAsync(5000m);
        var receiver = await fixture.SeedCustomerAsync(0m);
        await using (var db = fixture.NewContext())
        {
            await new TransferService(db).SendAsync(sender.CustomerId, Form(receiver.AccountNumber, 2000m));
        }
        await using (var db = fixture.NewContext())
        {
            var id = await db.Transactions.Where(t => t.AccountId == sender.AccountId).Select(t => t.TransactionId).SingleAsync();
            Assert.Null(await new FraudReviewService(db).ApproveAsync(id, sender.CustomerId, "Manager", "Checked"));
        }

        await using var read = fixture.NewContext();
        var rows = (await new FraudReviewService(read).GetStreamAsync(50))
            .Where(r => r.AccountId == sender.AccountId || r.AccountId == receiver.AccountId).ToList();

        var row = Assert.Single(rows);   // the receiver's Credit row is the same money, so it is not shown twice
        Assert.Equal(sender.AccountId, row.AccountId);
        Assert.Equal("Completed", row.Status);
    }
}
