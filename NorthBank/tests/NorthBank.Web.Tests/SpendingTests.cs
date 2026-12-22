using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class SpendingTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private static readonly DateTime ThisMonth = new(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);

    private async Task<long> Add(Account account, string direction, decimal amount, int? category = null,
        string type = "Transfer", string status = "Completed", int monthsAgo = 0, string prefix = "S-")
    {
        await using var db = fixture.NewContext();
        var row = new Transaction
        {
            TransactionRef = prefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)), AccountId = account.AccountId,
            Direction = direction, TransactionType = type, Amount = amount, Status = status, CategoryId = category,
            CreatedAt = ThisMonth.AddMonths(-monthsAgo),   // the first moment of the month: also tests the border
        };
        db.Transactions.Add(row);
        await db.SaveChangesAsync();
        return row.TransactionId;
    }

    private async Task<T> With<T>(Func<SpendingService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new SpendingService(db));
    }

    private Task<InsightsDto> Insights(Account account) => With(s => s.GetInsightsAsync(account.CustomerId));

    private async Task<SendResult> Send(Account from, string destination, int? category)
    {
        await using var db = fixture.NewContext();
        return await new TransferService(db).SendAsync(from.CustomerId, new TransferDto
        {
            Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)), Recipient = "Some Person",
            Bank = "Other Bank", Destination = destination, Amount = 10m, CategoryId = category,
        });
    }

    [Fact]
    public async Task Savings_rate_counts_only_finished_money_and_real_income()
    {
        var me = await fixture.SeedCustomerAsync();
        var other = await fixture.SeedCustomerAsync();
        await Add(me, "Credit", 1000m);
        await Add(me, "Debit", 820m);
        await Add(me, "Debit", 50m, status: "OnHold");
        await Add(me, "Debit", 60m, status: "Blocked");
        await Add(me, "Credit", 60m, type: "Refund");
        await Add(me, "Credit", 8250m, type: "Deposit", prefix: "OPEN-");
        await Add(me, "Credit", 500m, monthsAgo: 1);
        await Add(other, "Debit", 999m);

        var i = await Insights(me);

        Assert.Equal((1000m, 820m, 180m, 18m), (i.MoneyIn, i.MoneyOut, i.Saved, i.SavingsRate));
    }

    [Fact]
    public async Task No_money_in_gives_no_rate_and_overspending_is_negative()
    {
        var me = await fixture.SeedCustomerAsync();
        await Add(me, "Debit", 120m);
        Assert.Null((await Insights(me)).SavingsRate);

        await Add(me, "Credit", 100m);
        Assert.Equal(-20m, (await Insights(me)).SavingsRate);
    }

    [Fact]
    public async Task Categories_are_summed_for_this_month_and_the_chart_has_six_months()
    {
        var me = await fixture.SeedCustomerAsync();
        await Add(me, "Debit", 30m, category: 1);
        await Add(me, "Debit", 20m, category: 1);
        await Add(me, "Debit", 40m, category: 3);
        await Add(me, "Debit", 5m);
        await Add(me, "Debit", 70m, category: 3, monthsAgo: 5);
        await Add(me, "Debit", 80m, category: 3, monthsAgo: 6);   // too old

        var i = await Insights(me);

        Assert.Equal([new("Shopping", 50m), new("Transport", 40m), new(null, 5m)], i.Categories);
        Assert.Equal([70m, 0m, 0m, 0m, 0m, 95m], i.Months.Select(m => m.Amount));
        Assert.Equal(ThisMonth, i.Months[^1].Month);
    }

    [Fact]
    public async Task Customer_can_sort_only_their_own_payments()
    {
        var me = await fixture.SeedCustomerAsync();
        var other = await fixture.SeedCustomerAsync();
        var mine = await Add(me, "Debit", 10m);
        var income = await Add(me, "Credit", 10m);
        var theirs = await Add(other, "Debit", 10m);

        Assert.Null(await With(s => s.SetCategoryAsync(me.CustomerId, mine, 3)));
        Assert.NotNull(await With(s => s.SetCategoryAsync(me.CustomerId, theirs, 3)));
        Assert.NotNull(await With(s => s.SetCategoryAsync(me.CustomerId, income, 3)));
        Assert.NotNull(await With(s => s.SetCategoryAsync(me.CustomerId, mine, 999)));

        await using (var db = fixture.NewContext())
        {
            Assert.Equal(3, (await db.Transactions.SingleAsync(t => t.TransactionId == mine)).CategoryId);
            Assert.Null((await db.Transactions.SingleAsync(t => t.TransactionId == theirs)).CategoryId);
        }
        Assert.Null(await With(s => s.SetCategoryAsync(me.CustomerId, mine, null)));   // back to "not sorted"
        Assert.Null(Assert.Single((await Insights(me)).Categories).Name);
    }

    [Fact]
    public async Task A_transfer_saves_its_category_and_offers_it_next_time()
    {
        var me = await fixture.SeedCustomerAsync();
        var destination = "GB" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8));

        Assert.Equal(SendOutcome.Refused, (await Send(me, destination, 999)).Outcome);
        Assert.Equal(SendOutcome.Sent, (await Send(me, destination, 2)).Outcome);
        Assert.Equal(SendOutcome.Sent, (await Send(me, destination, 3)).Outcome);

        await using var db = fixture.NewContext();
        var page = await new TransferService(db).GetTransferPageAsync(me.CustomerId);
        Assert.Equal(["Friends & family", "Other"], page.Categories.Select(c => c.Name).TakeLast(2));
        Assert.Equal(new Dictionary<string, int> { [destination] = 3 }, page.LastCategories);
        Assert.Equal([3, 2], page.History.Select(t => t.CategoryId));
    }
}
