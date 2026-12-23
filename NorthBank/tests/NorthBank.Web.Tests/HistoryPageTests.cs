using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class HistoryPageTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    // 30 transactions, one an hour: number 0 is the oldest. Every third one is money in.
    private async Task<int> SeedAsync(string name)
    {
        var account = await fixture.SeedCustomerAsync();
        await using var db = fixture.NewContext();
        var start = DateTime.UtcNow.AddDays(-3);
        for (var i = 0; i < 30; i++)
            db.Transactions.Add(new Transaction
            {
                TransactionRef = $"T-{account.AccountId}-R{i:D2}", AccountId = account.AccountId,
                Direction = i % 3 == 0 ? "Credit" : "Debit", TransactionType = "Transfer", Amount = i + 1,
                Description = $"{name} {i:D2}", CreatedAt = start.AddHours(i),
            });
        await db.SaveChangesAsync();
        return account.CustomerId;
    }

    private async Task<HistoryPageDto> Page(int customerId, string? direction = null, string? search = null, int page = 1)
    {
        await using var db = fixture.NewContext();
        return await new TransferService(db).GetHistoryPageAsync(customerId,
            new HistoryFilterDto { Direction = direction, Search = search, PageNumber = page });
    }

    [Fact]
    public async Task Pages_hold_every_own_transaction_once_newest_first()
    {
        var me = await SeedAsync("Mine");
        await SeedAsync("Other");

        var first = await Page(me);
        var second = await Page(me, page: 2);

        Assert.Equal((30, 1, 2, 25, 5), (first.Total, first.PageNumber, first.PageCount, first.Items.Count, second.Items.Count));
        Assert.Equal(Enumerable.Range(0, 30).Reverse().Select(i => $"Mine {i:D2}"), first.Items.Concat(second.Items).Select(t => t.Description));
    }

    [Theory]
    [InlineData(-5, 1)]
    [InlineData(int.MaxValue, 2)]
    public async Task A_wrong_page_number_shows_the_nearest_page(int asked, int shown)
    {
        var me = await SeedAsync("Mine");
        var page = await Page(me, page: asked);
        Assert.Equal(shown, page.PageNumber);
        Assert.NotEmpty(page.Items);
    }

    [Fact]
    public async Task Direction_and_search_work_together_and_never_find_another_customer()
    {
        var me = await SeedAsync("Mine");
        await SeedAsync("Other");

        Assert.Equal(10, (await Page(me, "in")).Total);
        Assert.Equal(20, (await Page(me, "out")).Total);
        Assert.Equal("Mine 07", Assert.Single((await Page(me, search: " mine 07 ")).Items).Description);
        Assert.Equal(0, (await Page(me, "in", "Mine 07")).Total);   // number 7 is money out
        Assert.Equal(0, (await Page(me, search: "Other")).Total);
        Assert.Equal(0, (await Page(me, search: "%")).Total);       // a plain sign, not "everything"
        Assert.EndsWith("12", Assert.Single((await Page(me, search: "R12")).Items).Description);   // by reference
    }

    [Fact]
    public async Task A_new_customer_sees_one_empty_page()
    {
        var page = await Page((await fixture.SeedCustomerAsync()).CustomerId);
        Assert.Equal((0, 1, 1), (page.Total, page.PageNumber, page.PageCount));
        Assert.Empty(page.Items);
    }
}
