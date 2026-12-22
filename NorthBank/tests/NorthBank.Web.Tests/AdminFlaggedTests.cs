using System.Security.Cryptography;
using NorthBank.Web.DTOs;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class AdminFlaggedTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private static TransferDto Form(string destination, decimal amount) => new()
    {
        Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)),
        Recipient = "Some Person", Bank = "NorthBank", Destination = destination, Amount = amount,
    };

    [Fact]
    public async Task Flagged_lists_medium_and_high_transfers_but_not_low_ones()
    {
        var sender = await fixture.SeedCustomerAsync(10000m);
        var receiver = await fixture.SeedCustomerAsync(0m);
        await using (var db = fixture.NewContext())
        {
            await new TransferService(db).SendAsync(sender.CustomerId, Form(receiver.AccountNumber, 2000m));   // first transfer, new recipient: High, held
        }
        await using (var db = fixture.NewContext())
        {
            await new TransferService(db).SendAsync(sender.CustomerId, Form(receiver.AccountNumber, 10m));     // known recipient, small: Low
        }

        await using var read = fixture.NewContext();
        var rows = (await new FraudReviewService(read).GetFlaggedAsync(100)).Where(r => r.SenderName == "Test Person").ToList();

        var row = Assert.Single(rows);
        Assert.Equal(2000m, row.Amount);
        Assert.Equal("High", row.Level);
        Assert.Equal("OnHold", row.Status);
        Assert.Contains("NewRecipient", row.Reasons);
    }
}
