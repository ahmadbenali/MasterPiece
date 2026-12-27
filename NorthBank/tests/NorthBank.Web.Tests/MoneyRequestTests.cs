using System.Reflection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class MoneyRequestTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private async Task<T> With<T>(Func<MoneyRequestService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        var pins = new PinService(db, new AuthService(db, new PasswordHasher<User>()), new PasswordHasher<Customer>());
        return await work(new MoneyRequestService(db, new TransferService(db), pins));
    }

    private Task<SendResult> Accept(Account payer, int id, string pin = "1234") => With(s => s.AcceptAsync(payer.CustomerId, id, pin));
    private Task<string?> Ask(Account requester, Account payer, decimal amount) =>
        With(s => s.CreateAsync(requester.CustomerId, new MoneyRequestFormDto { Account = payer.AccountNumber, Amount = amount }));

    // somebody with money and a PIN is asked for an amount
    private async Task<(Account Requester, Account Payer, int Id)> Asked(decimal amount = 20m, decimal balance = 100m)
    {
        var (requester, payer) = (await fixture.SeedCustomerAsync(0), await fixture.SeedCustomerAsync(balance));
        await using var db = fixture.NewContext();
        await new PinService(db, null!, new PasswordHasher<Customer>()).CreateAsync(payer.CustomerId, "1234");
        Assert.Null(await Ask(requester, payer, amount));
        return (requester, payer, await db.MoneyRequests.Where(r => r.PayerId == payer.CustomerId).Select(r => r.MoneyRequestId).SingleAsync());
    }

    private async Task<decimal> Balance(Account a)
    {
        await using var db = fixture.NewContext();
        return await db.Accounts.Where(x => x.AccountId == a.AccountId).Select(x => x.Balance).SingleAsync();
    }

    private async Task<List<string>> Messages(Account a)
    {
        await using var db = fixture.NewContext();
        return await db.Notifications.Where(n => n.UserId == a.CustomerId).OrderBy(n => n.NotificationId).Select(n => n.Message).ToListAsync();
    }

    private async Task<string> StatusFor(Account a)   // the word this person sees on the page
    {
        var page = await With(s => s.GetPageAsync(a.CustomerId));
        return Assert.Single(page.AskedOfMe.Concat(page.AskedByMe)).Status;
    }

    [Fact]
    public async Task Accept_pays_the_requester_and_tells_them_once()
    {
        var (requester, payer, id) = await Asked();
        Assert.Equal([$"Test Person asks you for {20m:C}."], await Messages(payer));
        Assert.Equal(("Waiting", "Waiting"), (await StatusFor(payer), await StatusFor(requester)));

        Assert.Equal(SendOutcome.Sent, (await Accept(payer, id)).Outcome);

        Assert.Equal((80m, 20m), (await Balance(payer), await Balance(requester)));
        Assert.Equal(("Paid", "Paid"), (await StatusFor(payer), await StatusFor(requester)));
        Assert.Equal([$"You received {20m:C} from Test Person."], await Messages(requester));
    }

    [Fact]
    public async Task Decline_moves_no_money_and_tells_the_requester_without_a_name()
    {
        var (requester, payer, id) = await Asked();
        Assert.Null(await With(s => s.DeclineAsync(payer.CustomerId, id)));
        Assert.Equal(MoneyRequestService.Closed, await With(s => s.DeclineAsync(payer.CustomerId, id)));
        Assert.Equal(MoneyRequestService.Closed, (await Accept(payer, id)).Error);

        Assert.Equal((100m, 0m), (await Balance(payer), await Balance(requester)));
        Assert.Equal("Declined", await StatusFor(requester));
        Assert.Equal([$"Your request for {20m:C} to account {payer.AccountNumber} was declined."], await Messages(requester));
        Assert.Equal("", Assert.Single((await With(s => s.GetPageAsync(requester.CustomerId))).AskedByMe).Who);
    }

    [Fact]
    public async Task Wrong_pin_pays_nothing_and_the_request_still_waits()
    {
        var (requester, payer, id) = await Asked();
        Assert.Contains("Wrong PIN", (await Accept(payer, id, "0000")).Error);
        Assert.Equal((100m, 0m), (await Balance(payer), await Balance(requester)));
        Assert.Equal("Waiting", await StatusFor(payer));
        await using (var db = fixture.NewContext())
            Assert.Equal(1, await db.Customers.Where(c => c.CustomerId == payer.CustomerId).Select(c => c.PinFailedTries).SingleAsync());
        Assert.Equal(SendOutcome.Sent, (await Accept(payer, id)).Outcome);
    }

    [Fact]
    public async Task Accepting_many_times_at_once_pays_once()
    {
        var (requester, payer, id) = await Asked();
        // 4, because PinService counts every try before it checks the PIN and stops after 5 at the same moment
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Accept(payer, id)));

        Assert.Single(results, r => r.Outcome == SendOutcome.Sent);
        Assert.All(results.Where(r => r.Outcome != SendOutcome.Sent), r => Assert.Equal(MoneyRequestService.Closed, r.Error));
        Assert.Equal((80m, 20m), (await Balance(payer), await Balance(requester)));
        await using var db = fixture.NewContext();
        Assert.Equal(1, await db.Transactions.CountAsync(t => t.AccountId == payer.AccountId));
        Assert.Single(await Messages(requester));
    }

    [Fact]
    public async Task Accept_decline_and_cancel_at_once_have_one_winner()
    {
        for (var round = 0; round < 5; round++)
        {
            var (requester, payer, id) = await Asked();
            var accept = Accept(payer, id);
            var decline = With(s => s.DeclineAsync(payer.CustomerId, id));
            var cancel = With(s => s.CancelAsync(requester.CustomerId, id));
            await Task.WhenAll(accept, decline, cancel);

            var paid = (await accept).Outcome == SendOutcome.Sent;
            Assert.Equal(1, (paid ? 1 : 0) + (await decline is null ? 1 : 0) + (await cancel is null ? 1 : 0));
            Assert.Equal(paid ? 20m : 0m, await Balance(requester));
        }
    }

    [Fact]
    public async Task Only_the_person_who_was_asked_may_answer_and_only_the_requester_may_cancel()
    {
        var (requester, payer, id) = await Asked();
        var (_, stranger, _) = await Asked();   // has money and the same PIN
        foreach (var wrong in new[] { stranger, requester })
        {
            Assert.Equal(MoneyRequestService.Closed, (await Accept(wrong, id)).Error);
            Assert.Equal(MoneyRequestService.Closed, await With(s => s.DeclineAsync(wrong.CustomerId, id)));
        }
        foreach (var wrong in new[] { stranger, payer })
            Assert.Equal(MoneyRequestService.Closed, await With(s => s.CancelAsync(wrong.CustomerId, id)));
        // the transfer itself checks the payer too, not only the page before it
        await using (var db = fixture.NewContext())
            Assert.Equal(MoneyRequestService.Closed, (await new TransferService(db).SendAsync(stranger.CustomerId, new TransferDto
            {
                Reference = "TX-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(), Recipient = "X", Bank = "NorthBank", Destination = requester.AccountNumber, Amount = 20m,
            }, id)).Error);

        Assert.Equal((100m, 100m, 0m), (await Balance(stranger), await Balance(payer), await Balance(requester)));
        Assert.Equal("Waiting", await StatusFor(payer));

        Assert.Null(await With(s => s.CancelAsync(requester.CustomerId, id)));
        Assert.Equal(MoneyRequestService.Closed, (await Accept(payer, id)).Error);
    }

    [Fact]
    public async Task A_refused_payment_leaves_the_request_waiting()
    {
        var (requester, payer, id) = await Asked(amount: 200m, balance: 100m);
        Assert.Contains("Not enough money", (await Accept(payer, id)).Error);
        Assert.Equal("Waiting", await StatusFor(payer));

        await using (var db = fixture.NewContext())
            await db.Accounts.Where(a => a.AccountId == payer.AccountId).ExecuteUpdateAsync(s => s.SetProperty(a => a.Balance, 300m));
        Assert.Equal(SendOutcome.Sent, (await Accept(payer, id)).Outcome);
        Assert.Equal(200m, await Balance(requester));
    }

    [Fact]
    public async Task The_daily_limit_still_applies()
    {
        var (_, payer, id) = await Asked(amount: 2501m, balance: 9000m);
        await using (var db = fixture.NewContext())   // no hold, so that the limit is what stops it
            await db.FraudRules.ExecuteUpdateAsync(s => s.SetProperty(r => r.HoldScore, 1m));
        try { Assert.Contains("daily limit", (await Accept(payer, id)).Error); }
        finally
        {
            await using var db = fixture.NewContext();
            await db.FraudRules.ExecuteUpdateAsync(s => s.SetProperty(r => r.HoldScore, 0.70m));
        }
        Assert.Equal((9000m, "Waiting"), (await Balance(payer), await StatusFor(payer)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task On_hold_only_the_payer_knows_until_staff_decide(bool approve)
    {
        var (requester, payer, id) = await Asked(amount: 2400m, balance: 5000m);
        Assert.Equal(SendOutcome.Held, (await Accept(payer, id)).Outcome);
        Assert.Equal(("Being checked", "Waiting"), (await StatusFor(payer), await StatusFor(requester)));
        Assert.Empty(await Messages(requester));
        Assert.Equal(MoneyRequestService.Closed, (await Accept(payer, id)).Error);
        Assert.Equal(MoneyRequestService.Closed, await With(s => s.CancelAsync(requester.CustomerId, id)));

        await using (var db = fixture.NewContext())
        {
            var transfer = await db.Transactions.Where(t => t.AccountId == payer.AccountId).Select(t => t.TransactionId).SingleAsync();
            var review = new FraudReviewService(db);
            Assert.Null(approve ? await review.ApproveAsync(transfer, payer.CustomerId, "Manager", "Checked") : await review.RejectAsync(transfer, payer.CustomerId, "Manager", "Checked"));
        }

        var word = approve ? "Paid" : "Not paid";
        Assert.Equal((word, word), (await StatusFor(payer), await StatusFor(requester)));
        Assert.Equal(approve ? (2600m, 2400m) : (5000m, 0m), (await Balance(payer), await Balance(requester)));
        Assert.Equal([approve ? $"You received {2400m:C} from Test Person." : $"Your request for {2400m:C} was not paid."], await Messages(requester));
    }

    [Fact]
    public async Task A_bad_request_is_refused_and_a_second_waiting_one_too()
    {
        var (me, other) = (await fixture.SeedCustomerAsync(), await fixture.SeedCustomerAsync());
        foreach (var amount in new[] { 0m, -5m, 1.005m, 1_000_001m }) Assert.NotNull(await Ask(me, other, amount));
        Assert.Contains("yourself", await Ask(me, me, 5m));
        Assert.Contains("No active", await With(s => s.CreateAsync(me.CustomerId, new MoneyRequestFormDto { Account = "NB9999999901", Amount = 5m })));
        Assert.Empty(await Messages(other));

        var answers = await Task.WhenAll(Ask(me, other, 5m), Ask(me, other, 5m));   // a double click
        Assert.Single(answers, a => a is null);
        Assert.Single(await Messages(other));
        Assert.Null(await Ask(other, me, 5m));   // the other way round is a different request
    }

    [Theory]
    [InlineData(nameof(CustomerController.Requests))]
    [InlineData(nameof(CustomerController.AcceptRequest))]
    [InlineData(nameof(CustomerController.DeclineRequest))]
    [InlineData(nameof(CustomerController.CancelRequest))]
    public void Changes_are_POST_and_need_the_antiforgery_token(string action)
    {
        var method = typeof(CustomerController).GetMethods().Single(m => m.Name == action && m.GetParameters().Length > 0);
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
