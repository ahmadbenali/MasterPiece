using System.Reflection;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class CustomerAdminTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private async Task<string?> SetCustomer(int id, bool active, int by)
    {
        await using var db = fixture.NewContext();
        return await new CustomerAdminService(db).SetCustomerActiveAsync(id, active, by, "Manager");
    }

    private async Task<string?> SetAccount(int id, bool active, int by)
    {
        await using var db = fixture.NewContext();
        return await new CustomerAdminService(db).SetAccountActiveAsync(id, active, by, "Admin");
    }

    private async Task<SendOutcome> Send(Account from, Account to)
    {
        await using var db = fixture.NewContext();
        return (await new TransferService(db).SendAsync(from.CustomerId, new TransferDto
        {
            Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)),
            Recipient = "Some Person", Bank = "NorthBank", Destination = to.AccountNumber, Amount = 10m,
        })).Outcome;
    }

    [Fact]
    public async Task Suspended_customer_cannot_log_in_or_stay_logged_in_until_reactivated()
    {
        var hasher = new PasswordHasher<User>();
        var customer = await fixture.SeedCustomerAsync();
        var staff = await fixture.SeedCustomerAsync();
        string email;
        await using (var db = fixture.NewContext())
        {
            var user = await db.Users.SingleAsync(u => u.UserId == customer.CustomerId);
            user.PasswordHash = hasher.HashPassword(user, "Right@12345");
            email = user.Email;
            await db.SaveChangesAsync();
        }
        long session;
        await using (var db = fixture.NewContext())
            session = (await new AuthService(db, hasher).LoginAsync(new LoginDto { Email = email, Password = "Right@12345" })).User!.SessionId;
        async Task<(bool LogsIn, bool StaysIn)> Access()
        {
            await using var db = fixture.NewContext();
            var auth = new AuthService(db, hasher);
            return ((await auth.LoginAsync(new LoginDto { Email = email, Password = "Right@12345" })).User is not null,
                await auth.IsActiveAsync(customer.CustomerId, session));
        }

        Assert.Equal((true, true), await Access());
        Assert.Null(await SetCustomer(customer.CustomerId, active: false, staff.CustomerId));
        Assert.Equal((false, false), await Access());
        Assert.NotNull(await SetCustomer(customer.CustomerId, active: false, staff.CustomerId));   // already suspended
        Assert.Null(await SetCustomer(customer.CustomerId, active: true, staff.CustomerId));
        Assert.Equal((true, true), await Access());

        await using var read = fixture.NewContext();
        var log = await read.AuditLogs.Where(l => l.EntityType == "User" && l.EntityId == customer.CustomerId.ToString())
            .OrderBy(l => l.AuditId).ToListAsync();
        Assert.Equal(["SuspendCustomer", "ReactivateCustomer"], log.Select(l => l.Action));   // the refused one is not logged
        Assert.All(log, l => Assert.Equal(staff.CustomerId, l.UserId));
    }

    private async Task<string?> SetLimit(int id, decimal? limit, int by, string? reason = "Buys a car")
    {
        await using var db = fixture.NewContext();
        return await new CustomerAdminService(db).SetDailyLimitAsync(id, limit, reason, by);
    }

    private async Task<string?> SendAmount(Account from, Account to, decimal amount)
    {
        await using var db = fixture.NewContext();
        return (await new TransferService(db).SendAsync(from.CustomerId, new TransferDto
        {
            Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)),
            Recipient = "Some Person", Bank = "NorthBank", Destination = to.AccountNumber, Amount = amount,
        })).Error;
    }

    [Fact]
    public async Task A_new_daily_limit_counts_for_the_next_transfer_and_is_logged()
    {
        var me = await fixture.SeedCustomerAsync(10000m);
        var other = await fixture.SeedCustomerAsync(0m);
        var manager = (await fixture.SeedCustomerAsync()).CustomerId;

        Assert.Contains("daily limit", await SendAmount(me, other, 3000m));
        Assert.Null(await SetLimit(me.CustomerId, 4000m, manager));
        Assert.Null(await SendAmount(me, other, 3000m));
        Assert.Contains("$1,000.00", await SendAmount(me, other, 1000.01m));   // what is left of the 4,000
        Assert.Null(await SetLimit(me.CustomerId, 500m, manager, "  Asked by phone "));
        Assert.Contains("$0.00", await SendAmount(me, other, 1m));

        Assert.NotNull(await SetLimit(me.CustomerId, 500m, manager));          // already this limit
        Assert.NotNull(await SetLimit(me.CustomerId, 600m, manager, " "));
        Assert.NotNull(await SetLimit(me.CustomerId, 600m, manager, new string('x', 161)));
        foreach (var bad in new decimal?[] { null, 0m, 0.99m, -5m, 10.001m, 100_000.01m })
            Assert.Contains("Choose a daily limit", await SetLimit(me.CustomerId, bad, manager));
        Assert.Contains("no account", await SetLimit(int.MaxValue, 600m, manager));

        await using var db = fixture.NewContext();
        Assert.Equal(500m, await db.Accounts.Where(a => a.AccountId == me.AccountId).Select(a => a.DailyWireLimit).SingleAsync());
        Assert.Equal(2500m, await db.Accounts.Where(a => a.AccountId == other.AccountId).Select(a => a.DailyWireLimit).SingleAsync());
        var log = (await new CustomerOverviewService(db).GetAsync(me.CustomerId))!.StaffActions;
        Assert.Equal([("ChangeDailyLimit", "$4,000.00 → $500.00. Reason: Asked by phone"), ("ChangeDailyLimit", "$2,500.00 → $4,000.00. Reason: Buys a car")],
            log.Select(l => (l.Action, l.Details)));
    }

    [Fact]
    public async Task The_customers_own_limits_stay_at_or_below_the_banks()
    {
        var me = await fixture.SeedCustomerAsync();
        var manager = (await fixture.SeedCustomerAsync()).CustomerId;
        await using (var db = fixture.NewContext())
        {
            db.TransferLimits.Add(new TransferLimit { CustomerId = me.CustomerId, DailyLimit = 1000m, PerTransferLimit = 300m, UpdatedAt = DateTime.UtcNow });
            await db.Accounts.Where(a => a.AccountId == me.AccountId).ExecuteUpdateAsync(s => s.SetProperty(a => a.DailyWireLimit, (decimal?)null));
            await db.SaveChangesAsync();
        }
        async Task<(decimal, decimal)> Own()
        {
            await using var db = fixture.NewContext();
            return await db.TransferLimits.Where(l => l.CustomerId == me.CustomerId).Select(l => new ValueTuple<decimal, decimal>(l.DailyLimit, l.PerTransferLimit)).SingleAsync();
        }

        Assert.Null(await SetLimit(me.CustomerId, 5000m, manager));   // from "no limit"
        Assert.Equal((1000m, 300m), await Own());
        Assert.Null(await SetLimit(me.CustomerId, 500m, manager));
        Assert.Equal((500m, 300m), await Own());
        Assert.Null(await SetLimit(me.CustomerId, 200m, manager));
        Assert.Equal((200m, 200m), await Own());
    }

    [Fact]
    public void Only_a_manager_can_change_the_limit()
    {
        var method = typeof(AdminController).GetMethod(nameof(AdminController.SetDailyLimit))!;
        Assert.Equal("Manager", method.GetCustomAttribute<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>()!.Roles);
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }

    [Fact]
    public async Task Suspended_account_cannot_send_or_receive_and_keeps_its_money()
    {
        var a = await fixture.SeedCustomerAsync(500m);
        var b = await fixture.SeedCustomerAsync(500m);

        Assert.Null(await SetAccount(a.AccountId, active: false, b.CustomerId));
        Assert.Equal(SendOutcome.Refused, await Send(a, b));
        Assert.Equal(SendOutcome.Refused, await Send(b, a));
        Assert.Null(await SetAccount(a.AccountId, active: true, b.CustomerId));
        Assert.Equal(SendOutcome.Sent, await Send(a, b));

        await using var db = fixture.NewContext();
        Assert.Equal(490m, await db.Accounts.Where(x => x.AccountId == a.AccountId).Select(x => x.Balance).SingleAsync());
    }

    [Fact]
    public async Task Staff_and_closed_accounts_cannot_be_changed_here()
    {
        var account = await fixture.SeedCustomerAsync();
        await using (var db = fixture.NewContext())
        {
            await db.Users.Where(u => u.UserId == account.CustomerId).ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, "Admin"));
            await db.Accounts.Where(x => x.AccountId == account.AccountId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Closed"));
        }

        Assert.NotNull(await SetCustomer(account.CustomerId, active: false, account.CustomerId));
        Assert.NotNull(await SetAccount(account.AccountId, active: true, account.CustomerId));

        await using var read = fixture.NewContext();
        var page = await new CustomerAdminService(read).GetAsync();
        Assert.DoesNotContain(page.Customers, c => c.UserId == account.CustomerId);   // staff are not listed
        Assert.Contains(page.Accounts, x => x.AccountId == account.AccountId && x.Status == "Closed");
    }

    [Theory]
    [InlineData(nameof(AdminController.SetCustomerActive))]
    [InlineData(nameof(AdminController.SetAccountActive))]
    public void Changes_are_POST_only_and_need_the_antiforgery_token(string action)
    {
        var method = typeof(AdminController).GetMethod(action)!;
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
