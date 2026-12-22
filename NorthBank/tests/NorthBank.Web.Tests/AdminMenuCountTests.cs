using System.Security.Cryptography;
using NorthBank.Web.DTOs;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class AdminMenuCountTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    // the numbers in the admin menu must be the number of rows on the pages they link to
    [Fact]
    public async Task Menu_counts_match_the_stream_and_flagged_lists()
    {
        var sender = await fixture.SeedCustomerAsync(10000m);
        var receiver = await fixture.SeedCustomerAsync(0m);
        foreach (var amount in new[] { 10m, 1000m, 1200m })   // Low, Medium (large, known recipient), High (held)
        {
            await using var db = fixture.NewContext();
            await new TransferService(db).SendAsync(sender.CustomerId, new TransferDto
            {
                Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)),
                Recipient = "Some Person", Bank = "NorthBank", Destination = receiver.AccountNumber, Amount = amount,
            });
        }

        await using var read = fixture.NewContext();
        var review = new FraudReviewService(read);
        var counts = await review.GetMenuCountsAsync();

        Assert.Equal(3, counts.Stream);    // the receiver's Credit rows are not counted
        Assert.Equal(2, counts.Flagged);
        Assert.Equal((await review.GetStreamAsync(100)).Count, counts.Stream);
        Assert.Equal((await review.GetFlaggedAsync(100)).Count, counts.Flagged);
    }
}
