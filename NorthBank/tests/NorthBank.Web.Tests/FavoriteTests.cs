using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class FavoriteTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private async Task Send(int id, string destination)
    {
        await using var db = fixture.NewContext();
        var result = await new TransferService(db).SendAsync(id, new TransferDto
        {
            Reference = $"TX-{Guid.NewGuid().ToString("N")[..12].ToUpperInvariant()}", Recipient = "Sara", Bank = "NorthBank", Destination = destination, Amount = 5m, CategoryId = 7,
        });
        Assert.NotEqual(SendOutcome.Refused, result.Outcome);
    }

    private async Task<List<RecipientDto>> Recipients(int id)
    {
        await using var db = fixture.NewContext();
        return (await new TransferService(db).GetTransferPageAsync(id)).Recipients;
    }

    private async Task SetFavorite(int id, string destination, bool favorite)
    {
        await using var db = fixture.NewContext();
        await new TransferService(db).SetFavoriteAsync(id, destination, favorite);
    }

    [Fact]
    public async Task A_favorite_is_mine_only_and_can_be_removed()
    {
        var (me, other, friend) = (await fixture.SeedCustomerAsync(), await fixture.SeedCustomerAsync(), await fixture.SeedCustomerAsync());
        await Send(me.CustomerId, friend.AccountNumber);
        await Send(other.CustomerId, friend.AccountNumber);

        await SetFavorite(me.CustomerId, friend.AccountNumber, true);

        Assert.Equal(new RecipientDto("Sara", "NorthBank", friend.AccountNumber, true), Assert.Single(await Recipients(me.CustomerId)));
        Assert.False(Assert.Single(await Recipients(other.CustomerId)).IsFavorite);

        await SetFavorite(me.CustomerId, friend.AccountNumber, false);
        Assert.False(Assert.Single(await Recipients(me.CustomerId)).IsFavorite);
    }

    [Fact]
    public async Task A_stranger_cannot_become_a_favorite()
    {
        var (me, stranger) = (await fixture.SeedCustomerAsync(), await fixture.SeedCustomerAsync());
        await SetFavorite(me.CustomerId, stranger.AccountNumber, true);
        Assert.Empty(await Recipients(me.CustomerId));   // still "new" for the risk score
    }

    [Fact]
    public async Task Subscription_companies_are_not_in_the_list()
    {
        var (me, company) = (await fixture.SeedCustomerAsync(), await fixture.SeedCustomerAsync());
        await using var db = fixture.NewContext();
        db.SubscriptionPlans.Add(new SubscriptionPlan { Name = $"Plan {Guid.NewGuid():N}", Amount = 5m, AccountNumber = company.AccountNumber });
        await db.SaveChangesAsync();
        await Send(me.CustomerId, company.AccountNumber);
        Assert.Empty(await Recipients(me.CustomerId));
    }
}
