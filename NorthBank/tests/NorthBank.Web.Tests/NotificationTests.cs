using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class NotificationTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private static string Hex(int bytes) => Convert.ToHexString(RandomNumberGenerator.GetBytes(bytes));

    private static TransferDto To(Account to, decimal amount) => new()
    {
        Reference = "TX-" + Hex(6), Recipient = "Some Person", Bank = "NorthBank", Destination = to.AccountNumber, Amount = amount,
    };

    private async Task<SendOutcome> Send(Account from, TransferDto dto)
    {
        await using var db = fixture.NewContext();
        return (await new TransferService(db).SendAsync(from.CustomerId, dto)).Outcome;
    }

    private async Task<List<(string Message, string Link)>> Messages(Account a)
    {
        await using var db = fixture.NewContext();
        return (await db.Notifications.Where(n => n.UserId == a.CustomerId).OrderBy(n => n.NotificationId).ToListAsync())
            .Select(n => (n.Message, n.Link)).ToList();
    }

    [Fact]
    public async Task Receiver_is_told_once_and_a_refused_or_repeated_transfer_tells_nobody()
    {
        var a = await fixture.SeedCustomerAsync(100m);
        var b = await fixture.SeedCustomerAsync();
        var dto = To(b, 10m);
        Assert.Equal(SendOutcome.Sent, await Send(a, dto));
        Assert.Equal(SendOutcome.Refused, await Send(a, dto));          // the same form again
        Assert.Equal(SendOutcome.Refused, await Send(a, To(b, 500m)));  // not enough money

        Assert.Equal([($"You received {10m:C} from Test Person.", "/customer/history")], await Messages(b));
        Assert.Empty(await Messages(a));   // they just did it themselves
    }

    [Fact]
    public async Task The_page_can_ask_for_the_number_and_the_newest_unread_message()
    {
        var (me, other) = (await fixture.SeedCustomerAsync(), await fixture.SeedCustomerAsync());
        async Task<UnreadDto> Unread()
        {
            await using var db = fixture.NewContext();
            return await new NotificationService(db).GetUnreadAsync(me.CustomerId);
        }
        Assert.Equal(new UnreadDto(0, 0), await Unread());

        long newest;
        await using (var db = fixture.NewContext())
        {
            db.Notifications.Add(Notification.For(me.CustomerId, "One"));
            await db.SaveChangesAsync();
            var two = Notification.For(me.CustomerId, "Two");
            db.Notifications.Add(two);
            await db.SaveChangesAsync();
            newest = two.NotificationId;
            db.Notifications.Add(Notification.For(other.CustomerId, "Not mine"));
            await db.SaveChangesAsync();
        }
        Assert.Equal(new UnreadDto(2, newest), await Unread());

        await using (var db = fixture.NewContext()) await new NotificationService(db).OpenAsync(me.CustomerId);
        Assert.Equal(new UnreadDto(0, 0), await Unread());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Held_transfer_tells_the_sender_now_and_after_the_decision(bool approve)
    {
        var a = await fixture.SeedCustomerAsync(5000m);
        var b = await fixture.SeedCustomerAsync();
        Assert.Equal(SendOutcome.Held, await Send(a, To(b, 2400m)));
        Assert.Equal([($"Your transfer of {2400m:C} to Some Person is on hold. Was this you?", "/customer/fraudconfirmation")], await Messages(a));
        Assert.Empty(await Messages(b));   // the receiver must not know about a transfer on hold

        await using (var db = fixture.NewContext())
        {
            var id = await db.Transactions.Where(t => t.AccountId == a.AccountId).Select(t => t.TransactionId).SingleAsync();
            var review = new FraudReviewService(db);
            Assert.Null(approve ? await review.ApproveAsync(id, a.CustomerId, "Manager", "Checked") : await review.RejectAsync(id, a.CustomerId, "Manager", "Checked"));
            Assert.NotNull(await review.ApproveAsync(id, a.CustomerId, "Manager", "Checked"));   // decided already: no second message
        }

        var mine = await Messages(a);
        Assert.Equal(2, mine.Count);
        Assert.Equal(($"Your transfer of {2400m:C} to Some Person " + (approve ? "was approved." : "was not approved, and the money is back in your account."),
            "/customer/history"), mine[1]);
        Assert.Equal(approve ? 1 : 0, (await Messages(b)).Count);
    }

    [Fact]
    public async Task Cash_desk_tells_the_customer()
    {
        var a = await fixture.SeedCustomerAsync(100m);
        foreach (var (type, amount) in new[] { ("Deposit", 20m), ("Withdrawal", 30m), ("Withdrawal", 999m) })   // the last one is refused
        {
            await using var db = fixture.NewContext();
            await new CashDeskService(db).RecordAsync(new CashFormDto
            {
                Reference = "CD-" + Hex(6), AccountNumber = a.AccountNumber, Type = type, Amount = amount, Reason = "Secret staff note",
            }, a.CustomerId);
        }
        Assert.Equal([$"Cash deposit of {20m:C} to your account.", $"Cash withdrawal of {30m:C} from your account."],
            (await Messages(a)).Select(m => m.Message));
    }

    [Theory]
    [InlineData(5, false)]     // not enough money
    [InlineData(100, true)]    // somebody already used the payment's reference, so saving the transfer fails halfway
    [InlineData(100, false)]   // paid: no message
    public async Task Only_a_failed_subscription_payment_tells_the_customer(int balance, bool referenceTaken)
    {
        var day = new DateOnly(2026, 1, 31);
        var me = await fixture.SeedCustomerAsync(balance);
        var company = await fixture.SeedCustomerAsync(0);
        var other = await fixture.SeedCustomerAsync();
        var subscription = new Subscription
        {
            CustomerId = me.CustomerId, Amount = 15m, StartDate = day, NextPaymentDate = day, PaymentKey = Hex(4), CreatedAt = DateTime.UtcNow,
        };
        await using (var db = fixture.NewContext())
        {
            var plan = new SubscriptionPlan { Name = "Plan " + Hex(6), Amount = 15m, AccountNumber = company.AccountNumber };
            db.SubscriptionPlans.Add(plan);
            await db.SaveChangesAsync();
            subscription.PlanId = plan.PlanId;
            db.Subscriptions.Add(subscription);
            if (referenceTaken)
                db.Transactions.Add(new Transaction
                {
                    TransactionRef = $"TX-{subscription.PaymentKey}{day.DayNumber - new DateOnly(2020, 1, 1).DayNumber:X4}",
                    AccountId = other.AccountId, Direction = "Debit", TransactionType = "Transfer", Amount = 1m, Status = "Completed", CreatedAt = DateTime.UtcNow,
                });
            await db.SaveChangesAsync();
        }
        for (var round = 0; round < 2; round++)   // the worker comes back every minute
            await using (var db = fixture.NewContext())
                await new SubscriptionService(db, new TransferService(db)).PayAsync(subscription.SubscriptionId, day);

        var fails = balance < 15 || referenceTaken;
        var messages = await Messages(me);
        Assert.Equal(fails ? 1 : 0, messages.Count);
        if (fails) Assert.Equal((true, "/customer/subscriptions"), (messages[0].Message.Contains($"payment of {15m:C} failed."), messages[0].Link));

        await using var read = fixture.NewContext();
        Assert.Equal(fails ? balance : balance - 15m, await read.Accounts.Where(x => x.AccountId == me.AccountId).Select(x => x.Balance).SingleAsync());
        Assert.Equal(fails ? 0 : 1, await read.Transactions.CountAsync(t => t.AccountId == me.AccountId));
        Assert.True((await read.Subscriptions.SingleAsync(s => s.SubscriptionId == subscription.SubscriptionId)).NextPaymentDate > day);
    }

    [Fact]
    public async Task Opening_the_page_shows_only_my_messages_and_marks_them_read()
    {
        var me = await fixture.SeedCustomerAsync();
        var other = await fixture.SeedCustomerAsync();
        await using var db = fixture.NewContext();
        for (var i = 1; i <= 51; i++) db.Notifications.Add(Notification.For(me.CustomerId, $"Mine {i}"));
        db.Notifications.Add(Notification.For(other.CustomerId, "Not mine"));
        await db.SaveChangesAsync();
        var service = new NotificationService(db);
        Assert.Equal(51, await service.CountUnreadAsync(me.CustomerId));

        var first = await service.OpenAsync(me.CustomerId);
        Assert.Equal(50, first.Count);
        Assert.All(first, n => Assert.True(n.IsNew && n.Message.StartsWith("Mine")));
        Assert.Equal(0, await service.CountUnreadAsync(me.CustomerId));   // the 51st too
        Assert.All(await service.OpenAsync(me.CustomerId), n => Assert.False(n.IsNew));
        Assert.Equal(1, await service.CountUnreadAsync(other.CustomerId));
    }
}
