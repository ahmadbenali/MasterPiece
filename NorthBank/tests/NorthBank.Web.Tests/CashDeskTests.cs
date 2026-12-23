using System.Reflection;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class CashDeskTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private static CashFormDto Form(Account a, string type, decimal amount, string reason = "Counter cash") => new()
    {
        Reference = "CD-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)),
        AccountNumber = a.AccountNumber, Type = type, Amount = amount, Reason = reason,
    };

    private async Task<string?> Record(CashFormDto dto, int staffId)
    {
        await using var db = fixture.NewContext();
        return await new CashDeskService(db).RecordAsync(dto, staffId);
    }

    // the balance, and how many transaction rows and log rows the account has
    private async Task<(decimal Balance, int Rows, int Logs)> State(Account a)
    {
        await using var db = fixture.NewContext();
        var id = a.AccountId.ToString();
        return (await db.Accounts.Where(x => x.AccountId == a.AccountId).Select(x => x.Balance).SingleAsync(),
            await db.Transactions.CountAsync(t => t.AccountId == a.AccountId),
            await db.AuditLogs.CountAsync(l => l.EntityType == "Account" && l.EntityId == id));
    }

    [Fact]
    public async Task Deposit_and_withdrawal_change_the_balance_and_are_logged()
    {
        var a = await fixture.SeedCustomerAsync(100m);
        var staff = await fixture.SeedCustomerAsync();

        var deposit = Form(a, "Deposit", 50.25m, "Salary in cash");
        deposit.AccountNumber = " " + a.AccountNumber.ToLowerInvariant() + " ";   // typed carelessly
        Assert.Null(await Record(deposit, staff.CustomerId));
        Assert.Null(await Record(Form(a, "Withdrawal", 150.25m), staff.CustomerId));   // the whole balance
        Assert.Equal((0m, 2, 2), await State(a));

        await using var db = fixture.NewContext();
        var rows = await db.Transactions.Where(t => t.AccountId == a.AccountId).OrderBy(t => t.TransactionId).ToListAsync();
        Assert.Equal([("Credit", "Deposit", "Cash deposit"), ("Debit", "Withdrawal", "Cash withdrawal")],
            rows.Select(t => (t.Direction, t.TransactionType, t.Description!)));
        Assert.All(rows, t => Assert.Equal("Completed", t.Status));

        var page = await new CashDeskService(db).GetAsync();
        var row = page.Latest.Single(r => r.Reason == "Salary in cash");
        Assert.Equal((a.AccountNumber, "Deposit", 50.25m), (row.AccountNumber, row.Type, row.Amount));
    }

    [Fact]
    public async Task Same_form_twice_is_recorded_once_and_the_page_gives_a_new_form()
    {
        var a = await fixture.SeedCustomerAsync(100m);
        var form = Form(a, "Deposit", 10m);
        Assert.Null(await Record(form, a.CustomerId));
        Assert.NotNull(await Record(form, a.CustomerId));
        Assert.Equal((110m, 1, 1), await State(a));

        await using var db = fixture.NewContext();
        Assert.NotEqual(form.Reference, (await new CashDeskService(db).GetAsync(form)).Form.Reference);
    }

    [Theory]
    [InlineData(false)]   // one after the other
    [InlineData(true)]    // at the same moment
    public async Task Double_click_on_a_withdrawal_of_everything_says_already_recorded(bool sameMoment)
    {
        var a = await fixture.SeedCustomerAsync(100m);
        var form = Form(a, "Withdrawal", 100m);
        string?[] results = sameMoment
            ? await Task.WhenAll(Record(form, a.CustomerId), Record(form, a.CustomerId))
            : [await Record(form, a.CustomerId), await Record(form, a.CustomerId)];

        Assert.Single(results, r => r is null);
        Assert.Single(results, r => r == "This cash was already recorded.");   // not "Not enough money": the cash was taken
        Assert.Equal((0m, 1, 1), await State(a));
    }

    [Fact]
    public async Task Two_withdrawals_at_once_cannot_take_the_same_money()
    {
        var a = await fixture.SeedCustomerAsync(100m);
        var results = await Task.WhenAll(Record(Form(a, "Withdrawal", 80m), a.CustomerId), Record(Form(a, "Withdrawal", 80m), a.CustomerId));
        Assert.Single(results, r => r is null);
        Assert.Equal((20m, 1, 1), await State(a));
    }

    [Theory]
    [InlineData("Withdrawal", "100.01", "Too much")]
    [InlineData("Deposit", "0", "Zero")]
    [InlineData("Deposit", "-5", "Negative")]
    [InlineData("Deposit", "1.001", "Three decimals")]
    [InlineData("Deposit", "99999999999999999999", "Does not fit the column")]
    [InlineData("Deposit", "5", "  ")]
    [InlineData("Transfer", "5", "Wrong type")]
    public async Task Refused_entries_change_nothing(string type, string amount, string reason)
    {
        var a = await fixture.SeedCustomerAsync(100m);
        var dto = Form(a, type, decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), reason);
        Assert.NotNull(await Record(dto, a.CustomerId));
        Assert.Equal((100m, 0, 0), await State(a));
    }

    [Fact]
    public async Task Suspended_account_or_owner_and_unknown_number_are_refused()
    {
        var account = await fixture.SeedCustomerAsync(100m);
        var owner = await fixture.SeedCustomerAsync(100m);
        await using (var db = fixture.NewContext())
        {
            await db.Accounts.Where(x => x.AccountId == account.AccountId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Suspended"));
            await db.Users.Where(u => u.UserId == owner.CustomerId).ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, "Suspended"));
        }
        foreach (var a in new[] { account, owner })
        {
            Assert.NotNull(await Record(Form(a, "Deposit", 5m), a.CustomerId));
            Assert.NotNull(await Record(Form(a, "Withdrawal", 5m), a.CustomerId));
            Assert.Equal((100m, 0, 0), await State(a));
        }
        Assert.NotNull(await Record(Form(new Account { AccountNumber = "NB9999999999" }, "Deposit", 5m), owner.CustomerId));
    }

    [Fact]
    public void Only_staff_can_open_it_and_the_form_needs_the_antiforgery_token()
    {
        Assert.Equal("Admin,Manager", typeof(AdminController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        var post = typeof(AdminController).GetMethod(nameof(AdminController.CashDesk), [typeof(CashFormDto)])!;
        Assert.NotNull(post.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(post.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
