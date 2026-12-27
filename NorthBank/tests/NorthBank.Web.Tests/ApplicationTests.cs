using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

// sign-up, waiting for approval, approve and reject
public class ApplicationTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    public const string Password = "Right@123456";
    private readonly PasswordHasher<User> hasher = new();

    public static RegisterDto Form(string email, string name = "Lina Saleh") => new()
    {
        Name = name, Email = email, Password = Password, Phone = "+962 79 000 0000", DateOfBirth = new DateOnly(1995, 5, 20),
        NationalId = Guid.NewGuid().ToString("N")[..12], Address = "1 Test Street", City = "Amman",
    };

    private async Task<T> Auth<T>(Func<AuthService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new AuthService(db, hasher));
    }

    private async Task<T> Staff<T>(Func<CustomerAdminService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new CustomerAdminService(db));
    }

    private Task<LoginResult> Login(string email, string password = Password) =>
        Auth(a => a.LoginAsync(new LoginDto { Email = email, Password = password }));

    private async Task<(int Id, string Email)> SignUp()
    {
        var email = $"{Guid.NewGuid():N}@test.local";
        Assert.Null(await Auth(a => a.RegisterAsync(Form(email))));
        await using var db = fixture.NewContext();
        return (await db.Users.Where(u => u.Email == email).Select(u => u.UserId).SingleAsync(), email);
    }

    private async Task<string> AccountStatus(int id)
    {
        await using var db = fixture.NewContext();
        return await db.Accounts.Where(a => a.CustomerId == id).Select(a => a.Status).SingleAsync();
    }

    [Fact]
    public async Task A_new_customer_waits_and_only_the_right_password_shows_it()
    {
        var (id, email) = await SignUp();
        for (var i = 0; i < 7; i++)   // more than the wrong-password limit: asking again must not lock the login
        {
            var result = await Login(email);
            Assert.Null(result.User);
            Assert.Contains("waiting for approval", result.Message);
        }
        Assert.Null((await Login(email, "wrong")).Message);
        Assert.Equal("Inactive", await AccountStatus(id));

        await using var db = fixture.NewContext();
        Assert.Equal(1, await db.LoginSessions.CountAsync(s => s.UserId == id));   // only the wrong password
    }

    [Fact]
    public async Task A_waiting_customer_cannot_receive_money()
    {
        var (id, _) = await SignUp();
        var sender = await fixture.SeedCustomerAsync();
        await using var db = fixture.NewContext();
        var number = await db.Accounts.Where(a => a.CustomerId == id).Select(a => a.AccountNumber).SingleAsync();
        var result = await new TransferService(db).SendAsync(sender.CustomerId, new TransferDto
        {
            Reference = $"TX-{Guid.NewGuid().ToString("N")[..12].ToUpperInvariant()}", Recipient = "Lina", Bank = "NorthBank", Destination = number, Amount = 5m, CategoryId = 7,
        });
        Assert.Equal(SendOutcome.Refused, result.Outcome);
    }

    [Fact]
    public async Task Approve_opens_the_login_and_the_account_once_and_is_logged_without_the_id_number()
    {
        var staff = (await fixture.SeedCustomerAsync()).CustomerId;
        var (id, email) = await SignUp();
        var nationalId = Assert.Single(await Staff(s => s.GetApplicationsAsync()), a => a.CustomerId == id).NationalId!;

        Assert.Null(await Staff(s => s.ApproveAsync(id, staff, "Admin")));
        Assert.NotNull(await Staff(s => s.ApproveAsync(id, staff, "Admin")));
        Assert.NotNull(await Staff(s => s.RejectAsync(id, "too late", staff, "Admin")));

        Assert.NotNull((await Login(email)).User);
        Assert.Equal("Active", await AccountStatus(id));
        Assert.DoesNotContain(await Staff(s => s.GetApplicationsAsync()), a => a.CustomerId == id);
        await using var db = fixture.NewContext();
        var log = await db.AuditLogs.SingleAsync(l => l.EntityType == "User" && l.EntityId == id.ToString());
        Assert.Equal(("ApproveCustomer", staff), (log.Action, log.UserId));
        Assert.DoesNotContain(nationalId, log.Details);
    }

    [Fact]
    public async Task Reject_needs_a_reason_the_customer_sees_it_and_staff_can_approve_later()
    {
        var staff = (await fixture.SeedCustomerAsync()).CustomerId;
        var (id, email) = await SignUp();
        Assert.NotNull(await Staff(s => s.RejectAsync(id, "  ", staff, "Admin")));
        Assert.Contains("waiting", (await Login(email)).Message);

        Assert.Null(await Staff(s => s.RejectAsync(id, "The ID number is not clear.", staff, "Admin")));
        var result = await Login(email);
        Assert.Null(result.User);
        Assert.Contains("The ID number is not clear.", result.Message);
        Assert.Equal("Inactive", await AccountStatus(id));

        Assert.Null(await Staff(s => s.ApproveAsync(id, staff, "Admin")));
        Assert.NotNull((await Login(email)).User);
    }

    [Fact]
    public async Task Reactivate_cannot_skip_the_approval_and_staff_or_active_users_cannot_be_rejected()
    {
        var active = await fixture.SeedCustomerAsync();
        var (id, _) = await SignUp();
        Assert.NotNull(await Staff(s => s.SetCustomerActiveAsync(id, true, active.CustomerId, "Admin")));
        Assert.NotNull(await Staff(s => s.RejectAsync(active.CustomerId, "x", active.CustomerId, "Admin")));
        await using var db = fixture.NewContext();
        var account = await db.Accounts.SingleAsync(a => a.CustomerId == id);
        Assert.NotNull(await Staff(s => s.SetAccountActiveAsync(account.AccountId, true, active.CustomerId, "Admin")));
    }

    [Fact]
    public async Task An_id_number_or_email_is_used_once_and_a_refusal_saves_nothing()
    {
        var first = Form($"{Guid.NewGuid():N}@test.local");
        first.NationalId = "ab-1234 " + first.NationalId[..8];
        Assert.Null(await Auth(a => a.RegisterAsync(first)));

        var second = Form($"{Guid.NewGuid():N}@test.local");
        second.NationalId = first.NationalId.Replace("-", "").Replace(" ", "").ToUpperInvariant();   // the same number, typed differently
        Assert.Contains("ID or passport", await Auth(a => a.RegisterAsync(second)));
        Assert.Contains("email", await Auth(a => a.RegisterAsync(Form(first.Email))));

        await using var db = fixture.NewContext();
        Assert.False(await db.Users.AnyAsync(u => u.Email == second.Email));
    }

    public static TheoryData<string, Action<RegisterDto>> Bad => new()
    {
        { "phone", f => f.Phone = "" }, { "phone", f => f.Phone = "abc" }, { "date of birth", f => f.DateOfBirth = null },
        { "18", f => f.DateOfBirth = RegisterDto.LatestBirthDate.AddDays(1) }, { "date of birth", f => f.DateOfBirth = new DateOnly(1800, 1, 1) },
        { "ID", f => f.NationalId = " " }, { "ID", f => f.NationalId = "12-34" }, { "ID", f => f.NationalId = "<script>" },
        { "address", f => f.Address = "" }, { "city", f => f.City = " " }, { "income", f => f.MonthlyIncome = -1 },
    };

    [Theory]
    [MemberData(nameof(Bad), DisableDiscoveryEnumeration = true)]
    public void Missing_or_wrong_information_is_refused(string word, Action<RegisterDto> spoil)
    {
        var form = Form("a@test.local");
        Assert.Empty(Errors(form));   // the optional fields are empty here
        form.DateOfBirth = RegisterDto.LatestBirthDate;
        Assert.Empty(Errors(form));   // 18 today
        spoil(form);
        Assert.Contains(word, Assert.Single(Errors(form)).ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    private static List<ValidationResult> Errors(RegisterDto form)
    {
        var errors = new List<ValidationResult>();
        Validator.TryValidateObject(form, new ValidationContext(form), errors, true);
        return errors;
    }

    [Theory]
    [InlineData(nameof(AdminController.ApproveCustomer))]
    [InlineData(nameof(AdminController.RejectCustomer))]
    public void Decisions_are_POST_and_need_the_antiforgery_token(string action)
    {
        var method = typeof(AdminController).GetMethod(action)!;
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
