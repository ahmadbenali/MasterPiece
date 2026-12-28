using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class CompanyTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private static readonly DateOnly Day = new(2026, 1, 31);

    private async Task<T> With<T>(Func<CompanyService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new CompanyService(db));
    }

    private async Task<T> Customer<T>(Func<SubscriptionService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new SubscriptionService(db, new TransferService(db)));
    }

    private Task<string?> Save(int manager, string name, decimal price, int planId = 0, string? account = null) =>
        With(s => s.SaveAsync(new CompanyFormDto { PlanId = planId, Name = name, Price = price, AccountNumber = account }, manager));

    private async Task<(int Manager, Account Company, CompanyRowDto Row)> Seed(decimal price = 15m)
    {
        var manager = (await fixture.SeedCustomerAsync()).CustomerId;
        var name = $"Gym {Guid.NewGuid():N}";
        var company = await fixture.SeedCustomerAsync(0);
        Assert.Null(await Save(manager, $"  {name} ", price, account: company.AccountNumber));
        var row = (await With(s => s.GetAsync())).Single(c => c.Name == name);
        return (manager, company, row);
    }

    private async Task<List<(string, string?)>> Log(int planId)
    {
        await using var db = fixture.NewContext();
        return (await db.AuditLogs.Where(l => l.EntityType == "Company" && l.EntityId == planId.ToString()).OrderBy(l => l.AuditId).ToListAsync())
            .Select(l => (l.Action, l.Details)).ToList();
    }

    private async Task<decimal> Balance(Account account)
    {
        await using var db = fixture.NewContext();
        return await db.Accounts.Where(a => a.AccountId == account.AccountId).Select(a => a.Balance).SingleAsync();
    }

    [Fact]
    public async Task A_new_company_gets_the_money_and_a_new_price_is_only_for_new_subscribers()
    {
        var (manager, company, row) = await Seed();
        var (first, second) = (await fixture.SeedCustomerAsync(100m), await fixture.SeedCustomerAsync(100m));
        Assert.Null(await Customer(s => s.SubscribeAsync(first.CustomerId, row.PlanId, Day, Day)));

        Assert.Null(await Save(manager, "New name " + row.Name[^8..], 20m, planId: row.PlanId));
        Assert.Null(await Customer(s => s.SubscribeAsync(second.CustomerId, row.PlanId, Day, Day)));
        foreach (var id in await Customer(s => s.GetDueAsync(Day))) await Customer(async s => { await s.PayAsync(id, Day); return 0; });

        Assert.Equal((85m, 80m, 35m), (await Balance(first), await Balance(second), await Balance(company)));
        var after = (await With(s => s.GetAsync())).Single(c => c.PlanId == row.PlanId);
        Assert.Equal((20m, 2, company.AccountNumber, false), (after.Price, after.Subscribers, after.AccountNumber, after.IsStopped));
        Assert.Equal([("AddCompany", $"{row.Name}, $15.00 a month, account {company.AccountNumber}"), ("EditCompany", $"{row.Name}, $15.00 → {after.Name}, $20.00")], await Log(row.PlanId));
    }

    [Fact]
    public async Task A_company_at_another_bank_is_paid_once_and_is_not_a_customer()
    {
        var manager = (await fixture.SeedCustomerAsync()).CustomerId;
        var me = await fixture.SeedCustomerAsync(100m);
        var (name, number) = ($"Gym {Guid.NewGuid():N}", $"JO94{Guid.NewGuid():N}"[..30].ToUpperInvariant());
        await using var db = fixture.NewContext();
        var users = await db.Users.CountAsync();

        Assert.Null(await Save(manager, name, 15m, account: string.Join(" ", number.ToLowerInvariant().Chunk(4).Select(c => new string(c)))));
        Assert.Equal(users, await db.Users.CountAsync());
        var row = (await With(s => s.GetAsync())).Single(c => c.Name == name);
        Assert.Equal((number, null, null), (row.AccountNumber, row.Owner, row.AccountType));

        Assert.Null(await Save(manager, name, 20m, row.PlanId, account: me.AccountNumber));   // an edit never changes the account
        Assert.Equal(number, (await With(s => s.GetAsync())).Single(c => c.Name == name).AccountNumber);

        Assert.Null(await Customer(s => s.SubscribeAsync(me.CustomerId, row.PlanId, Day, Day)));
        var id = (await Customer(s => s.GetAsync(me.CustomerId, Day))).Mine.Single().SubscriptionId;
        await Customer(async s => { await s.PayAsync(id, Day); return 0; });
        await db.Subscriptions.Where(s => s.SubscriptionId == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.NextPaymentDate, Day));   // as after a crash
        await Customer(async s => { await s.PayAsync(id, Day); return 0; });

        Assert.Equal(80m, await Balance(me));
        var paid = await db.Transactions.SingleAsync(t => t.AccountId == me.AccountId);
        Assert.Equal(("Debit", "SWIFT", "Completed"), (paid.Direction, paid.Rail, paid.Status));
        Assert.False(await db.Transactions.AnyAsync(t => t.CounterAccountId == me.AccountId));
        Assert.EndsWith(": paid", (await db.Subscriptions.SingleAsync(s => s.SubscriptionId == id)).LastResult);
        Assert.Empty((await new TransferService(db).GetTransferPageAsync(me.CustomerId)).Recipients);
    }

    [Fact]
    public async Task A_company_account_that_the_bank_opened_gets_the_new_name_and_no_money_requests()
    {
        var (manager, company, row) = await Seed();
        await using var db = fixture.NewContext();
        await db.Accounts.Where(a => a.AccountId == company.AccountId).ExecuteUpdateAsync(s => s.SetProperty(a => a.AccountType, "Company"));

        var newName = "Renamed " + row.Name[^8..];
        Assert.Null(await Save(manager, newName, 15m, row.PlanId));
        Assert.Equal(newName, await db.Users.Where(u => u.UserId == company.CustomerId).Select(u => u.FullName).SingleAsync());

        var asker = await fixture.SeedCustomerAsync();
        Assert.Contains("company", await new MoneyRequestService(db, new TransferService(db), null!).CreateAsync(asker.CustomerId, new MoneyRequestFormDto { Account = company.AccountNumber, Amount = 5m }));
    }

    [Fact]
    public async Task A_company_that_uses_the_account_of_a_person_keeps_the_name_of_that_person()
    {
        var (manager, _, row) = await Seed();
        var person = await fixture.SeedCustomerAsync(0);
        await using var db = fixture.NewContext();
        await db.SubscriptionPlans.Where(p => p.PlanId == row.PlanId).ExecuteUpdateAsync(s => s.SetProperty(p => p.AccountNumber, person.AccountNumber));

        Assert.Null(await Save(manager, "Old " + row.Name[^8..], 15m, row.PlanId));
        Assert.Equal("Test Person", await db.Users.Where(u => u.UserId == person.CustomerId).Select(u => u.FullName).SingleAsync());
    }

    [Fact]
    public async Task A_stopped_company_keeps_its_subscribers_but_takes_no_new_ones()
    {
        var (manager, company, row) = await Seed();
        var (mine, paused, late) = (await fixture.SeedCustomerAsync(100m), await fixture.SeedCustomerAsync(100m), await fixture.SeedCustomerAsync(100m));
        Assert.Null(await Customer(s => s.SubscribeAsync(mine.CustomerId, row.PlanId, Day, Day)));
        Assert.Null(await Customer(s => s.SubscribeAsync(paused.CustomerId, row.PlanId, Day, Day)));
        async Task<SubscriptionsPageDto> Page(Account a) => await Customer(s => s.GetAsync(a.CustomerId, Day));
        var (mineId, pausedId) = ((await Page(mine)).Mine.Single().SubscriptionId, (await Page(paused)).Mine.Single().SubscriptionId);
        Assert.Null(await Customer(s => s.SetActiveAsync(paused.CustomerId, pausedId, false, Day)));

        Assert.Null(await With(s => s.SetStoppedAsync(row.PlanId, true, manager)));
        Assert.NotNull(await With(s => s.SetStoppedAsync(row.PlanId, true, manager)));       // already stopped
        Assert.NotNull(await With(s => s.SetStoppedAsync(-1, true, manager)));

        Assert.DoesNotContain((await Page(late)).Available, p => p.PlanId == row.PlanId);
        Assert.Contains("no new subscribers", await Customer(s => s.SubscribeAsync(late.CustomerId, row.PlanId, Day, Day)));   // from an old page
        Assert.Null(await Customer(s => s.SetActiveAsync(paused.CustomerId, pausedId, true, Day)));
        await Customer(async s => { await s.PayAsync(mineId, Day); return 0; });
        Assert.Equal(15m, await Balance(company));

        Assert.Null(await With(s => s.SetStoppedAsync(row.PlanId, false, manager)));
        Assert.Contains((await Page(late)).Available, p => p.PlanId == row.PlanId);
        Assert.Equal(["AddCompany", "StopCompany", "OfferCompany"], (await Log(row.PlanId)).Select(l => l.Item1));
    }

    [Fact]
    public async Task Refused_changes_save_and_log_nothing()
    {
        var (manager, _, row) = await Seed();
        var other = (await Seed()).Row;
        await using var db = fixture.NewContext();
        var before = (await With(s => s.GetAsync())).Count;

        Assert.Contains("already has this name", await Save(manager, row.Name, 5m, account: "JO94CBJO0010000000000131000302"));
        foreach (var bad in new[] { null, "", "12345", "AB_12345", new string('1', 35) })
            Assert.Contains("valid account number", await Save(manager, "New " + row.Name[^8..], 5m, account: bad));
        Assert.Contains("No NorthBank account", await Save(manager, "New " + row.Name[^8..], 5m, account: "nb 99999999-01"));   // a typing mistake
        await db.Accounts.Where(a => a.AccountNumber == other.AccountNumber).ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, "Frozen"));
        Assert.Contains("not active", await Save(manager, "New " + row.Name[^8..], 5m, account: other.AccountNumber));
        Assert.Contains("already has this name", await Save(manager, other.Name, 5m, planId: row.PlanId));
        Assert.Contains("two decimals", await Save(manager, row.Name, 5.001m, planId: row.PlanId));
        Assert.Contains("Nothing changed", await Save(manager, row.Name, 15m, planId: row.PlanId));
        Assert.Contains("not found", await Save(manager, "A", 5m, planId: -1));

        Assert.Equal(before, (await With(s => s.GetAsync())).Count);
        Assert.Single(await Log(row.PlanId));
    }

    [Theory]
    [InlineData("Gym", 0)]
    [InlineData("Gym", 2500.01)]
    [InlineData(" ", 5)]
    public void The_form_refuses_a_bad_name_or_price(string name, double price)
    {
        var form = new CompanyFormDto { Name = name, Price = (decimal)price };
        Assert.False(Validator.TryValidateObject(form, new ValidationContext(form), null, validateAllProperties: true));
    }

    [Theory]
    [InlineData(nameof(ManagerController.SaveAtm))]
    [InlineData(nameof(ManagerController.DeleteAtm))]
    [InlineData(nameof(ManagerController.SaveCompany))]
    [InlineData(nameof(ManagerController.SetCompanyStopped))]
    public void Changes_are_POST_and_need_the_antiforgery_token(string action)
    {
        var method = typeof(ManagerController).GetMethod(action)!;
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
