using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class SecurityTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private const string Password = "Right@123456";
    private readonly PasswordHasher<User> hasher = new();

    private async Task<(int Id, string Email, Account Account)> Seed(decimal balance = 5000m)
    {
        var account = await fixture.SeedCustomerAsync(balance);
        await using var db = fixture.NewContext();
        var user = await db.Users.SingleAsync(u => u.UserId == account.CustomerId);
        user.PasswordHash = hasher.HashPassword(user, Password);
        await db.SaveChangesAsync();
        return (user.UserId, user.Email, account);
    }

    private async Task<T> Auth<T>(Func<AuthService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new AuthService(db, hasher));
    }

    private async Task<T> Security<T>(Func<SecurityService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new SecurityService(db, new AuthService(db, hasher)));
    }

    private async Task<long> Login(string email, string device) =>
        (await Auth(a => a.LoginAsync(new LoginDto { Email = email, Password = Password }, device))).User!.SessionId;

    private Task<bool> Works(int id, long session) => Auth(a => a.IsActiveAsync(id, session));

    private Task<string?> SetLimits(int id, decimal daily, decimal single, string password = Password) =>
        Security(s => s.SetLimitsAsync(id, new TransferLimitsFormDto { DailyLimit = daily, PerTransferLimit = single, CurrentPassword = password }));

    private async Task<SendResult> Send(int id, string destination, decimal amount)
    {
        await using var db = fixture.NewContext();
        return await new TransferService(db).SendAsync(id, new TransferDto
        {
            Reference = $"TX-{Guid.NewGuid().ToString("N")[..12].ToUpperInvariant()}", Recipient = "Friend", Bank = "NorthBank", Destination = destination, Amount = amount, CategoryId = 7,
        });
    }

    [Fact]
    public async Task Ending_a_login_stops_only_that_login_and_only_my_own()
    {
        var (id, email, _) = await Seed();
        var (otherId, otherEmail, _) = await Seed();
        var laptop = await Login(email, "Chrome on Windows");
        var phone = await Login(email, "Safari on iPhone");
        var others = await Login(otherEmail, "Firefox on Linux");

        await Auth(async a => { await a.EndSessionAsync(id, others); return 0; });   // not mine
        Assert.True(await Works(otherId, others));
        Assert.False(await Works(id, others));   // my id with somebody else's login
        Assert.False(await Works(id, 0));        // a cookie from before sessions were saved

        await Auth(async a => { await a.EndSessionAsync(id, phone); return 0; });
        Assert.False(await Works(id, phone));
        Assert.True(await Works(id, laptop));

        var tablet = await Login(email, "Safari on iPad");
        await Auth(async a => { await a.EndOtherSessionsAsync(id, laptop); return 0; });
        Assert.False(await Works(id, tablet));
        Assert.True(await Works(id, laptop));
        Assert.True(await Works(otherId, others));
    }

    [Fact]
    public async Task A_new_password_logs_out_every_other_device()
    {
        var (id, email, _) = await Seed();
        var mine = await Login(email, "Chrome on Windows");
        var thief = await Login(email, "Chrome on Android");

        Assert.NotNull(await Auth(a => a.ChangePasswordAsync(id, new ChangePasswordDto { CurrentPassword = "wrong", NewPassword = "Next@1234567" }, mine)));
        Assert.True(await Works(id, thief));

        Assert.Null(await Auth(a => a.ChangePasswordAsync(id, new ChangePasswordDto { CurrentPassword = Password, NewPassword = "Next@1234567" }, mine)));
        Assert.False(await Works(id, thief));
        Assert.True(await Works(id, mine));
    }

    private async Task<long?> Asked(int id, long session) => (await Security(s => s.GetOtherLoginAsync(id, session)))?.SessionId;

    private Task Answer(int id, long session, long about, bool mine) =>
        Security(async s => { await s.AnswerLoginAsync(id, session, about, mine); return 0; });

    [Fact]
    public async Task A_customer_login_writes_one_message_and_a_wrong_password_or_staff_login_none()
    {
        var (id, email, _) = await Seed();
        await Login(email, "Safari on iPhone");
        await Auth(a => a.LoginAsync(new LoginDto { Email = email, Password = "wrong" }, "Chrome on Android"));

        var (staffId, staffEmail, _) = await Seed();
        await using var db = fixture.NewContext();
        await db.Users.Where(u => u.UserId == staffId).ExecuteUpdateAsync(u => u.SetProperty(x => x.Role, "Admin"));
        await Login(staffEmail, "Chrome on Windows");

        var message = await db.Notifications.SingleAsync(n => n.UserId == id);
        Assert.StartsWith("New login: Safari on iPhone.", message.Message);
        Assert.Equal("/customer/security", message.Link);
        Assert.False(await db.Notifications.AnyAsync(n => n.UserId == staffId));
    }

    [Fact]
    public async Task Yes_counts_only_for_the_device_that_said_it()
    {
        var (id, email, _) = await Seed();
        var laptop = await Login(email, "Chrome on Windows");
        Assert.Null(await Asked(id, laptop));

        var thief = await Login(email, "Chrome on Android");
        var thief2 = await Login(email, "Firefox on Linux");
        await Answer(id, thief2, laptop, true);
        await Answer(id, thief2, thief, true);
        Assert.Null(await Asked(id, thief2));

        Assert.Equal(thief, await Asked(id, laptop));   // the oldest first
        await Answer(id, laptop, thief, true);
        Assert.Equal(thief2, await Asked(id, laptop));
        await Answer(id, laptop, thief2, false);
        Assert.Null(await Asked(id, laptop));
        Assert.False(await Works(id, thief2));
        Assert.True(await Works(id, thief));
    }

    [Fact]
    public async Task Popup_and_answer_never_touch_another_customer_or_this_login()
    {
        var (id, email, _) = await Seed();
        var (otherId, otherEmail, _) = await Seed();
        var mine = await Login(email, "Chrome on Windows");
        var stranger = await Login(otherEmail, "Chrome on Windows");

        Assert.Null(await Asked(id, mine));
        await Answer(id, mine, stranger, false);
        await Answer(id, mine, stranger, true);
        await Answer(id, mine, mine, false);
        Assert.True(await Works(otherId, stranger));
        Assert.True(await Works(id, mine));

        var phone = await Login(email, "Safari on iPhone");
        Assert.Equal(phone, await Asked(id, mine));   // the answer about the stranger was not saved
        await using var db = fixture.NewContext();
        await db.LoginSessions.Where(s => s.SessionId == phone).ExecuteUpdateAsync(u => u.SetProperty(s => s.LastSeenAt, DateTime.UtcNow.AddMinutes(-31)));
        Assert.Null(await Asked(id, mine));   // its cookie is over
    }

    [Fact]
    public async Task The_automatic_check_is_not_activity_and_still_refuses_an_ended_login()
    {
        var (id, email, _) = await Seed();
        var session = await Login(email, "Chrome on Windows");
        await using var db = fixture.NewContext();
        await db.LoginSessions.Where(s => s.SessionId == session).ExecuteUpdateAsync(u => u.SetProperty(s => s.LastSeenAt, DateTime.UtcNow.AddMinutes(-10)));
        Task<DateTime?> LastSeen() => db.LoginSessions.Where(s => s.SessionId == session).Select(s => s.LastSeenAt).SingleAsync();
        var before = await LastSeen();

        Assert.True(await Auth(a => a.IsActiveAsync(id, session, isActivity: false)));
        Assert.Equal(before, await LastSeen());
        Assert.True(await Works(id, session));
        Assert.NotEqual(before, await LastSeen());

        await Auth(async a => { await a.EndSessionAsync(id, session); return 0; });
        Assert.False(await Auth(a => a.IsActiveAsync(id, session, isActivity: false)));
    }

    [Fact]
    public async Task Page_shows_this_device_first_hides_old_logins_and_lists_wrong_passwords()
    {
        var (id, email, _) = await Seed();
        var current = await Login(email, "Chrome on Windows");
        var phone = await Login(email, "Safari on iPhone");
        var old = await Login(email, "Firefox on Linux");
        await using (var db = fixture.NewContext())
            await db.LoginSessions.Where(s => s.SessionId == old).ExecuteUpdateAsync(u => u.SetProperty(s => s.LastSeenAt, DateTime.UtcNow.AddMinutes(-31)));
        await Auth(a => a.LoginAsync(new LoginDto { Email = email, Password = "wrong" }, "Chrome on Android"));

        var page = await Security(s => s.GetAsync(id, current));

        Assert.Equal([current, phone], page.Active.Select(d => d.SessionId));
        Assert.Equal([true, false], page.Active.Select(d => d.IsCurrent));
        Assert.Equal(4, page.Recent.Count);
        Assert.Equal(("Chrome on Android", false), (page.Recent[0].DeviceName, page.Recent[0].IsSuccessful));
        Assert.Equal((2500m, 2500m, 2500m), (page.BankLimit, page.DailyLimit, page.PerTransferLimit));
    }

    [Theory]
    [InlineData(2500.01, 100)]   // above the bank's limit
    [InlineData(500, 501)]       // one transfer above the day
    [InlineData(500, 0)]
    [InlineData(500, -5)]
    [InlineData(500.001, 100)]
    public async Task Bad_limits_are_refused(decimal daily, decimal single)
    {
        var (id, _, _) = await Seed();
        Assert.Contains("Choose limits", await SetLimits(id, daily, single));
    }

    [Fact]
    public async Task Limits_need_the_password_and_stop_transfers()
    {
        var (id, _, _) = await Seed();
        var friend = (await Seed(0)).Account.AccountNumber;

        Assert.Contains("Wrong current password", await SetLimits(id, 300, 200, "wrong"));
        Assert.Equal("Password check while logged in", Assert.Single((await Security(s => s.GetAsync(id, 0))).Recent).DeviceName);   // not a stranger
        Assert.Null(await SetLimits(id, 300, 200));

        Assert.Contains("for one transfer", (await Send(id, friend, 200.01m)).Error);
        Assert.Null((await Send(id, friend, 200m)).Error);
        Assert.Contains("daily limit of $300.00. You can still send $100.00", (await Send(id, friend, 150m)).Error);

        Assert.Null(await SetLimits(id, 100, 100));   // lower than what was already sent today
        Assert.Contains("You can still send $0.00", (await Send(id, friend, 1m)).Error);

        await using var db = fixture.NewContext();
        var logs = await db.AuditLogs.Where(l => l.UserId == id).OrderBy(l => l.AuditId).Select(l => l.Details).ToListAsync();
        Assert.Equal(["Before: none. After: $300.00 a day, $200.00 a transfer", "Before: $300.00 a day, $200.00 a transfer. After: $100.00 a day, $100.00 a transfer"], logs);
        var account = Assert.Single(await new TransferService(db).GetAccountsAsync(id));
        Assert.Equal((100m, 100m), (account.DailyWireLimit, account.PerTransferLimit));
    }

    [Fact]
    public async Task The_fraud_rules_keep_using_the_banks_limit()
    {
        var (id, _, _) = await Seed();
        var friend = (await Seed(0)).Account.AccountNumber;
        Assert.Null(await SetLimits(id, 200, 200));

        await Send(id, friend, 190m);   // 95% of my own limit, but little for the bank

        await using var db = fixture.NewContext();
        var factors = await (from t in db.Transactions
                             join a in db.FraudAssessments on t.TransactionId equals a.TransactionId
                             where db.Accounts.Any(x => x.AccountId == t.AccountId && x.CustomerId == id)
                             select a.Factors.Select(f => f.FactorName).ToList()).SingleAsync();
        Assert.DoesNotContain("HighDailyTotal", factors);
    }

    [Theory]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36 Edg/140.0.0.0", "Edge on Windows")]
    [InlineData("Mozilla/5.0 (Linux; Android 15) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Mobile Safari/537.36", "Chrome on Android")]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1", "Safari on iPhone")]
    [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 10.15; rv:140.0) Gecko/20100101 Firefox/140.0", "Firefox on Mac")]
    [InlineData("<script>alert(1)</script>", "Unknown browser")]
    [InlineData("", "Unknown browser")]
    public void Device_name_comes_from_the_browser_text(string agent, string expected)
    {
        var http = new DefaultHttpContext();
        http.Request.Headers.UserAgent = agent;
        Assert.Equal(expected, http.Request.DeviceName());
    }

    [Theory]
    [InlineData(nameof(CustomerController.EndLogin))]
    [InlineData(nameof(CustomerController.SetLimits))]
    [InlineData(nameof(CustomerController.AnswerLogin))]
    public void Changes_are_POST_and_need_the_antiforgery_token(string action)
    {
        var method = typeof(CustomerController).GetMethod(action)!;
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
