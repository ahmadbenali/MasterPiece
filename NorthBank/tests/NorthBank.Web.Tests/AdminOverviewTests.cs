using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.DTOs;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class AdminOverviewTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private async Task<long> Send(int customerId, string destination, decimal amount)
    {
        await using var db = fixture.NewContext();
        var reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
        await new TransferService(db).SendAsync(customerId, new TransferDto
        {
            Reference = reference, Recipient = "Some Person", Bank = "NorthBank", Destination = destination, Amount = amount,
        });
        return await db.Transactions.Where(t => t.TransactionRef == reference).Select(t => t.TransactionId).SingleAsync();
    }

    // one test, because the numbers count the whole database
    [Fact]
    public async Task Overview_counts_statuses_days_decisions_and_picks_the_riskiest_held_transfer()
    {
        await using (var empty = fixture.NewContext())
        {
            var none = await new FraudReviewService(empty).GetOverviewAsync();
            Assert.Equal(new int[7], none.PerDay);
            Assert.Null(none.Next);
        }

        var receiver = await fixture.SeedCustomerAsync(0m);
        var ids = new List<long>();
        for (var i = 0; i < 3; i++)   // three customers, each a large first transfer: High, held
            ids.Add(await Send((await fixture.SeedCustomerAsync(5000m)).CustomerId, receiver.AccountNumber, 2000m));
        var small = await Send((await fixture.SeedCustomerAsync(5000m)).CustomerId, (await fixture.SeedCustomerAsync(0m)).AccountNumber, 10m);   // Low, completed

        await using (var db = fixture.NewContext())
        {
            var review = new FraudReviewService(db);
            Assert.Null(await review.ApproveAsync(ids[0], receiver.CustomerId, "Manager", "Checked"));
            Assert.Null(await review.RejectAsync(ids[1], receiver.CustomerId, "Manager", "Checked"));
            // the small transfer happened yesterday
            await db.Transactions.Where(t => t.TransactionId == small)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.CreatedAt, t => t.CreatedAt.AddDays(-1)));
        }

        await using var read = fixture.NewContext();
        var o = await new FraudReviewService(read).GetOverviewAsync();

        Assert.Equal([0, 0, 0, 0, 0, 1, 4], o.PerDay);   // today: 3 transfers and 1 refund
        Assert.Equal(3, o.Completed);                    // approved, small, refund
        Assert.Equal(1, o.OnHold);
        Assert.Equal(1, o.Blocked);
        Assert.Equal(3, o.High);
        Assert.Equal(0, o.Medium);
        Assert.Equal(1, o.ApprovedToday);
        Assert.Equal(1, o.RejectedToday);
        Assert.Equal(ids[2], o.Next!.TransactionId);
        Assert.Equal(5, o.Recent.Count);
    }
}
