using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class CustomerOverviewTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private async Task<CustomerOverviewDto?> Get(int customerId)
    {
        await using var db = fixture.NewContext();
        return await new CustomerOverviewService(db).GetAsync(customerId);
    }

    private async Task Send(Account from, Account to, decimal amount)
    {
        await using var db = fixture.NewContext();
        await new TransferService(db).SendAsync(from.CustomerId, new TransferDto
        {
            Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)),
            Recipient = "Some Person", Bank = "NorthBank", Destination = to.AccountNumber, Amount = amount,
        });
    }

    [Fact]
    public async Task Numbers_and_lists_show_only_this_customer()
    {
        var me = await fixture.SeedCustomerAsync(10000m);
        var other = await fixture.SeedCustomerAsync(10000m);
        await Send(me, other, 2000m);                       // High: held, then rejected below
        await using (var db = fixture.NewContext())
        {
            var held = await db.Transactions.SingleAsync(t => t.AccountId == me.AccountId && t.Status == "OnHold");
            Assert.Null(await new FraudReviewService(db).RejectAsync(held.TransactionId, other.CustomerId, "Manager", "Not normal"));
        }
        await Send(other, me, 30m);
        await Send(me, other, 10m);
        await using (var db = fixture.NewContext())
        {
            db.Transactions.Add(new Transaction   // too old for "last 30 days"
            {
                TransactionRef = $"OLD-{me.AccountId}", AccountId = me.AccountId, Direction = "Debit", TransactionType = "Transfer",
                Amount = 500m, CreatedAt = DateTime.UtcNow.AddDays(-31),
            });
            db.LoginSessions.Add(new LoginSession { UserId = other.CustomerId, StartedAt = DateTime.UtcNow });
            db.LoginSessions.Add(new LoginSession { UserId = me.CustomerId, StartedAt = DateTime.UtcNow, DeviceName = "Chrome on Windows" });
            await db.SaveChangesAsync();
        }

        var page = (await Get(me.CustomerId))!;

        Assert.Equal((10m, 1), (page.SentLast30Days, page.Rejected));   // the rejected 2000 was not sent
        Assert.Contains(page.FlaggedTransfers, t => t is { Amount: 2000m, Level: "High", Status: "Blocked" });
        Assert.Equal(page.Flagged, page.FlaggedTransfers.Count);
        Assert.Equal("Chrome on Windows", Assert.Single(page.Logins).DeviceName);
        // both directions, and only a sent transfer has a page on Investigation
        Assert.Equal([(500m, false, true), (2000m, false, true), (2000m, true, false), (30m, true, false), (10m, false, true)],
            page.Movements.Reverse().Select(m => (m.Amount, m.IsIncoming, m.HasCase)));
        Assert.Equal(["Transfer", "Transfer to Some Person", "Refund of transfer to Some Person", "Transfer from Test Person", "Transfer to Some Person"],
            page.Movements.Reverse().Select(m => m.Label));
    }

    [Fact]
    public async Task Pot_moves_are_not_listed_but_the_money_in_pots_is_shown()
    {
        var me = await fixture.SeedCustomerAsync();
        await using (var db = fixture.NewContext())
        {
            var pot = new SavingsPot { CustomerId = me.CustomerId, Name = "Laptop", GoalAmount = 800m, Balance = 200m };
            db.SavingsPots.Add(pot);
            await db.SaveChangesAsync();
            db.Transactions.Add(new Transaction
            {
                TransactionRef = $"PT-{me.AccountId}", AccountId = me.AccountId, PotId = pot.PotId, Direction = "Debit",
                TransactionType = "PotIn", Amount = 200m, CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        var page = (await Get(me.CustomerId))!;

        Assert.Equal(200m, page.InPots);
        Assert.Empty(page.Movements);
    }

    [Fact]
    public async Task Staff_actions_are_those_on_this_customer_or_account()
    {
        // a user without an account, so the customer id and the account id below are different numbers
        await using (var db = fixture.NewContext())
        {
            db.Users.Add(new User { Email = $"{Guid.NewGuid():N}@test.local", PasswordHash = "x", FullName = "Agent", Role = "Admin", CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }
        var me = await fixture.SeedCustomerAsync();
        Assert.NotEqual(me.CustomerId, me.AccountId);
        var staff = await fixture.SeedCustomerAsync();
        await using (var db = fixture.NewContext())
        {
            void Log(string action, string entity, int id) => db.AuditLogs.Add(new AuditLog
            {
                UserId = staff.CustomerId, Action = action, EntityType = entity, EntityId = id.ToString(), CreatedAt = DateTime.UtcNow,
            });
            Log("SuspendCustomer", "User", me.CustomerId);
            Log("CashDeposit", "Account", me.AccountId);
            Log("SuspendCustomer", "User", staff.CustomerId);
            Log("CashDeposit", "Account", staff.AccountId);
            Log("ChangePin", "Customer", me.CustomerId);         // the customer did this
            Log("HandleMessage", "ContactMessage", me.CustomerId);
            await db.SaveChangesAsync();
        }

        Assert.Equal(["CashDeposit", "SuspendCustomer"], (await Get(me.CustomerId))!.StaffActions.Select(a => a.Action));
    }

    [Fact]
    public async Task Id_number_is_masked_and_missing_details_are_fine()
    {
        var me = await fixture.SeedCustomerAsync();
        var before = (await Get(me.CustomerId))!;   // no card, limits, phone or ID number
        Assert.Null(before.Card);
        Assert.Null(before.OwnDailyLimit);
        Assert.Null(before.NationalIdEnd);

        await using (var db = fixture.NewContext())
        {
            await db.Customers.Where(c => c.CustomerId == me.CustomerId).ExecuteUpdateAsync(s => s.SetProperty(c => c.NationalId, "9991234567"));
            db.Cards.Add(Card.Issue(me.AccountId));
            await db.SaveChangesAsync();
        }
        var after = (await Get(me.CustomerId))!;
        Assert.Equal("4567", after.NationalIdEnd);
        Assert.Equal("Active", after.Card!.Status);
    }

    [Fact]
    public async Task Staff_and_unknown_ids_are_not_found()
    {
        var staff = await fixture.SeedCustomerAsync();
        await using var db = fixture.NewContext();
        await db.Users.Where(u => u.UserId == staff.CustomerId).ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, "Admin"));

        Assert.Null(await Get(staff.CustomerId));
        Assert.Null(await Get(-1));
        var controller = new AdminController(null!, null!, null!, null!, null!, null!, null!, null!, null!, new CustomerOverviewService(db));
        Assert.IsType<NotFoundResult>(await controller.Customer(-1));
    }

    [Theory]
    [InlineData(true, "Customer")]
    [InlineData(false, "Management")]
    public async Task Suspend_goes_back_to_the_page_it_came_from(bool backToCustomer, string action)
    {
        var me = await fixture.SeedCustomerAsync();
        await using var db = fixture.NewContext();
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, me.CustomerId.ToString()), new(ClaimTypes.Role, "Manager")], "test")),
        };
        var controller = new AdminController(null!, new CustomerAdminService(db), null!, null!, null!, null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new NoTempData()),
        };

        var result = Assert.IsType<RedirectToActionResult>(await controller.SetCustomerActive(me.CustomerId, active: false, backToCustomer));

        Assert.Equal(action, result.ActionName);
        Assert.Equal(backToCustomer ? me.CustomerId : null, result.RouteValues?["id"]);
    }

    private class NoTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
