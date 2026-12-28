using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class SubscriptionTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private static readonly DateOnly Day = new(2026, 1, 31);

    private async Task<(Account Company, int PlanId)> SeedPlan(decimal amount = 15m)
    {
        var company = await fixture.SeedCustomerAsync(0);
        await using var db = fixture.NewContext();
        var plan = new SubscriptionPlan { Name = $"Plan {Guid.NewGuid():N}", Amount = amount, AccountNumber = company.AccountNumber };
        db.SubscriptionPlans.Add(plan);
        await db.SaveChangesAsync();
        return (company, plan.PlanId);
    }

    private async Task<T> With<T>(Func<SubscriptionService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new SubscriptionService(db, new TransferService(db)));
    }

    private Task Pay(int id, DateOnly today) => With(async s => { await s.PayAsync(id, today); return 0; });

    private async Task<int> Subscribe(Account me, int planId)
    {
        Assert.Null(await With(s => s.SubscribeAsync(me.CustomerId, planId, Day, Day)));
        return (await Row(me)).SubscriptionId;
    }

    private async Task<Subscription> Row(Account me)
    {
        await using var db = fixture.NewContext();
        return await db.Subscriptions.OrderByDescending(s => s.SubscriptionId).FirstAsync(s => s.CustomerId == me.CustomerId);
    }

    private async Task<decimal> Balance(Account account)
    {
        await using var db = fixture.NewContext();
        return (await db.Accounts.SingleAsync(a => a.AccountId == account.AccountId)).Balance;
    }

    private async Task SetUserStatus(Account me, string status)
    {
        await using var db = fixture.NewContext();
        await db.Users.Where(u => u.UserId == me.CustomerId).ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, status));
    }

    [Theory]
    [InlineData("2026-01-31", "2026-01-31", "2026-01-31")]
    [InlineData("2026-01-31", "2026-02-01", "2026-02-28")]
    [InlineData("2026-01-31", "2026-03-01", "2026-03-31")]   // back to the 31st
    [InlineData("2026-01-15", "2026-06-16", "2026-07-15")]
    [InlineData("2026-12-05", "2027-01-01", "2027-01-05")]
    [InlineData("2026-05-10", "2026-01-01", "2026-05-10")]   // not started yet
    public void Next_date_keeps_the_day_of_the_first_payment(string start, string from, string expected) =>
        Assert.Equal(DateOnly.Parse(expected), Subscription.NextDate(DateOnly.Parse(start), DateOnly.Parse(from)));

    [Fact]
    public async Task Due_payment_moves_the_money_once_with_its_category()
    {
        var me = await fixture.SeedCustomerAsync(100m);
        var (company, plan) = await SeedPlan();
        var id = await Subscribe(me, plan);
        Assert.Contains(id, await With(s => s.GetDueAsync(Day)));

        await Pay(id, Day);
        await Pay(id, Day);

        Assert.Equal((85m, 15m), (await Balance(me), await Balance(company)));
        var row = await Row(me);
        Assert.Equal((new DateOnly(2026, 2, 28), "31 Jan 2026: paid"), (row.NextPaymentDate, row.LastResult));
        Assert.DoesNotContain(id, await With(s => s.GetDueAsync(Day)));
        await using var db = fixture.NewContext();
        var category = (await db.Transactions.SingleAsync(t => t.AccountId == me.AccountId)).CategoryId;
        Assert.Equal("Subscriptions", (await db.SpendingCategories.SingleAsync(c => c.CategoryId == category)).Name);
    }

    [Fact]
    public async Task A_crash_after_the_money_moved_does_not_pay_again()
    {
        var me = await fixture.SeedCustomerAsync(100m);
        var id = await Subscribe(me, (await SeedPlan()).PlanId);
        await Pay(id, Day);
        await using (var db = fixture.NewContext())   // as if the app stopped before saving the new date
            await db.Subscriptions.Where(s => s.SubscriptionId == id)
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.NextPaymentDate, Day).SetProperty(s => s.LastResult, (string?)null));

        await Pay(id, Day);

        Assert.Equal(85m, await Balance(me));
        var row = await Row(me);
        Assert.Equal((new DateOnly(2026, 2, 28), "31 Jan 2026: paid"), (row.NextPaymentDate, row.LastResult));
    }

    [Fact]
    public async Task A_transfer_that_copies_the_reference_does_not_count_as_paid()
    {
        var me = await fixture.SeedCustomerAsync(100m);
        var friend = await fixture.SeedCustomerAsync(0);
        var (company, plan) = await SeedPlan();
        var id = await Subscribe(me, plan);
        var reference = $"TX-{(await Row(me)).PaymentKey}{Day.DayNumber - new DateOnly(2020, 1, 1).DayNumber:X4}";
        await using (var db = fixture.NewContext())
            Assert.Equal(SendOutcome.Sent, (await new TransferService(db).SendAsync(me.CustomerId, new TransferDto
            {
                Reference = reference, Recipient = "Friend", Bank = "NorthBank", Destination = friend.AccountNumber, Amount = 0.01m, CategoryId = 7,
            })).Outcome);

        await Pay(id, Day);

        Assert.Equal(0m, await Balance(company));
        Assert.Contains("payment failed", (await Row(me)).LastResult);
    }

    [Fact]
    public async Task Workers_at_the_same_moment_pay_once()
    {
        var me = await fixture.SeedCustomerAsync(100m);
        var id = await Subscribe(me, (await SeedPlan()).PlanId);

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Pay(id, Day)));
        await Pay(id, Day);

        Assert.Equal(85m, await Balance(me));
        Assert.EndsWith("paid", (await Row(me)).LastResult);
    }

    [Fact]
    public async Task After_months_offline_it_pays_once_and_continues_in_the_future()
    {
        var me = await fixture.SeedCustomerAsync(100m);
        var id = await Subscribe(me, (await SeedPlan()).PlanId);

        var later = new DateOnly(2026, 6, 10);
        await Pay(id, later);
        await Pay(id, later);

        Assert.Equal(85m, await Balance(me));
        Assert.Equal(new DateOnly(2026, 6, 30), (await Row(me)).NextPaymentDate);
    }

    [Fact]
    public async Task Not_enough_money_takes_nothing_and_waits_for_the_next_date()
    {
        var me = await fixture.SeedCustomerAsync(5m);
        var id = await Subscribe(me, (await SeedPlan()).PlanId);

        await Pay(id, Day);

        Assert.Equal(5m, await Balance(me));
        var row = await Row(me);
        Assert.Equal((new DateOnly(2026, 2, 28), "Active"), (row.NextPaymentDate, row.Status));
        Assert.Contains("payment failed. Not enough money", row.LastResult);
    }

    [Fact]
    public async Task A_payment_the_rules_hold_shows_under_review()
    {
        var me = await fixture.SeedCustomerAsync(5000m);
        var (company, plan) = await SeedPlan(2000m);   // large + new recipient + high daily total = High
        var id = await Subscribe(me, plan);

        await Pay(id, Day);

        Assert.Equal(0m, await Balance(company));
        Assert.Equal("31 Jan 2026: payment under review", (await Row(me)).LastResult);
    }

    [Fact]
    public async Task Paused_cancelled_or_suspended_is_never_paid_and_resume_skips_missed_dates()
    {
        var me = await fixture.SeedCustomerAsync(100m);
        var id = await Subscribe(me, (await SeedPlan()).PlanId);
        var april = new DateOnly(2026, 4, 30);

        Assert.Null(await With(s => s.SetActiveAsync(me.CustomerId, id, false, Day)));
        await Pay(id, Day);
        Assert.Null(await With(s => s.SetActiveAsync(me.CustomerId, id, true, new DateOnly(2026, 4, 1))));
        Assert.Equal(april, (await Row(me)).NextPaymentDate);

        await SetUserStatus(me, "Suspended");
        await Pay(id, april);
        await SetUserStatus(me, "Active");

        Assert.Null(await With(s => s.CancelAsync(me.CustomerId, id)));
        await Pay(id, april);
        Assert.Equal(100m, await Balance(me));
    }

    [Fact]
    public async Task Bad_requests_are_refused()
    {
        var me = await fixture.SeedCustomerAsync(100m);
        var other = await fixture.SeedCustomerAsync(100m);
        var (company, plan) = await SeedPlan();

        Assert.NotNull(await With(s => s.SubscribeAsync(me.CustomerId, plan, Day.AddDays(-1), Day)));
        Assert.NotNull(await With(s => s.SubscribeAsync(me.CustomerId, plan, default, Day)));   // no date in the form
        Assert.NotNull(await With(s => s.SubscribeAsync(me.CustomerId, plan, Day.AddYears(2), Day)));
        Assert.NotNull(await With(s => s.SubscribeAsync(me.CustomerId, -1, Day, Day)));
        Assert.NotNull(await With(s => s.SubscribeAsync(company.CustomerId, plan, Day, Day)));

        var id = await Subscribe(me, plan);
        Assert.Contains("already", await With(s => s.SubscribeAsync(me.CustomerId, plan, Day, Day)));
        Assert.NotNull(await With(s => s.SetActiveAsync(other.CustomerId, id, false, Day)));   // somebody else's
        Assert.NotNull(await With(s => s.CancelAsync(other.CustomerId, id)));
        Assert.Equal("Active", (await Row(me)).Status);

        Assert.Null(await With(s => s.CancelAsync(me.CustomerId, id)));
        Assert.Null(await With(s => s.SubscribeAsync(me.CustomerId, plan, Day, Day)));   // allowed again after a cancel
        var page = await With(s => s.GetAsync(me.CustomerId, Day));
        Assert.Single(page.Mine);
        Assert.DoesNotContain(page.Available, p => p.PlanId == plan);
    }

    [Theory]
    [InlineData(nameof(CustomerController.Subscribe))]
    [InlineData(nameof(CustomerController.SetSubscriptionActive))]
    [InlineData(nameof(CustomerController.CancelSubscription))]
    public void Changes_are_POST_and_need_the_antiforgery_token(string action)
    {
        var method = typeof(CustomerController).GetMethod(action)!;
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
