using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class StaffProfileTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private const string Password = "Right@123456";
    private readonly PasswordHasher<User> hasher = new();

    private async Task<(int Id, string Email)> Seed()
    {
        var account = await fixture.SeedCustomerAsync();
        await using var db = fixture.NewContext();
        var user = await db.Users.SingleAsync(u => u.UserId == account.CustomerId);
        user.PasswordHash = hasher.HashPassword(user, Password);
        await db.SaveChangesAsync();
        return (user.UserId, user.Email);
    }

    private async Task<T> With<T>(Func<AuthService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new AuthService(db, hasher));
    }

    private Task<bool> LogsIn(string email, string password) =>
        With(async a => (await a.LoginAsync(new LoginDto { Email = email, Password = password })).User is not null);

    [Fact]
    public async Task Badge_shows_only_my_own_details_and_latest_10_login_tries()
    {
        var (id, email) = await Seed();
        var (_, otherEmail) = await Seed();
        await using (var db = fixture.NewContext())
        {
            for (var i = 1; i <= 9; i++)
                db.LoginSessions.Add(new LoginSession { UserId = id, IsSuccessful = true, StartedAt = DateTime.UtcNow.AddDays(-i) });
            await db.SaveChangesAsync();
        }
        Assert.False(await LogsIn(email, "wrong"));
        Assert.True(await LogsIn(email, Password));
        Assert.False(await LogsIn(otherEmail, "wrong"));   // somebody else's try must not show

        var badge = await With(a => a.GetBadgeAsync(id));

        Assert.Equal(($"ST-{id:D4}", "Test Person", email, (string?)null), (badge.StaffNumber, badge.FullName, badge.Email, badge.Phone));
        Assert.Equal(10, badge.Logins.Count);
        Assert.Equal([true, false, true], badge.Logins.Take(3).Select(l => l.IsSuccessful));   // newest first
    }

    [Fact]
    public async Task Name_and_phone_are_saved_trimmed_and_an_empty_phone_is_removed()
    {
        var (id, email) = await Seed();

        await With(async a => { await a.UpdateProfileAsync(id, new ProfileFormDto { FullName = " Lina Saleh ", Phone = " +962 79 000 0000 " }); return 0; });
        Assert.Equal(new ProfileDto("Lina Saleh", email, "+962 79 000 0000", "Customer"), await With(a => a.GetProfileAsync(id)));

        await With(async a => { await a.UpdateProfileAsync(id, new ProfileFormDto { FullName = "Lina Saleh", Phone = " " }); return 0; });
        Assert.Null((await With(a => a.GetProfileAsync(id))).Phone);
    }

    [Fact]
    public async Task Email_changes_only_with_the_right_password_and_a_free_address()
    {
        var (id, email) = await Seed();
        var (_, taken) = await Seed();
        var fresh = $"{Guid.NewGuid():N}@test.local";

        Assert.NotNull(await With(a => a.ChangeEmailAsync(id, new ChangeEmailDto { Email = fresh, CurrentPassword = "wrong" })));
        Assert.NotNull(await With(a => a.ChangeEmailAsync(id, new ChangeEmailDto { Email = taken, CurrentPassword = Password })));
        Assert.True(await LogsIn(email, Password));

        Assert.Null(await With(a => a.ChangeEmailAsync(id, new ChangeEmailDto { Email = fresh, CurrentPassword = Password })));
        Assert.False(await LogsIn(email, Password));
        Assert.True(await LogsIn(fresh, Password));
    }

    [Fact]
    public async Task Password_changes_only_with_the_right_current_password()
    {
        var (id, email) = await Seed();
        const string next = "Next@1234567";

        Assert.NotNull(await With(a => a.ChangePasswordAsync(id, new ChangePasswordDto { CurrentPassword = "wrong", NewPassword = next })));
        Assert.True(await LogsIn(email, Password));

        Assert.Null(await With(a => a.ChangePasswordAsync(id, new ChangePasswordDto { CurrentPassword = Password, NewPassword = next })));
        Assert.False(await LogsIn(email, Password));
        Assert.True(await LogsIn(email, next));
    }

    [Fact]
    public async Task Checking_the_password_changes_nothing_and_is_not_saved_as_a_login()
    {
        var (id, email) = await Seed();

        Assert.Null(await With(a => a.CheckPasswordAsync(id, Password)));
        await using (var db = fixture.NewContext())
            Assert.Empty(await db.LoginSessions.Where(s => s.UserId == id).ToListAsync());

        Assert.NotNull(await With(a => a.CheckPasswordAsync(id, "wrong")));
        await using (var db = fixture.NewContext())
            Assert.False(Assert.Single(await db.LoginSessions.Where(s => s.UserId == id).ToListAsync()).IsSuccessful);   // counts toward the limit
        Assert.True(await LogsIn(email, Password));
    }

    [Fact]
    public async Task Guessing_the_current_password_is_limited_like_a_login()
    {
        var (id, _) = await Seed();
        for (var i = 0; i < AuthService.MaxFailedTries; i++)
            await With(a => a.ChangePasswordAsync(id, new ChangePasswordDto { CurrentPassword = "wrong", NewPassword = "Next@1234567" }));

        Assert.NotNull(await With(a => a.ChangePasswordAsync(id, new ChangePasswordDto { CurrentPassword = Password, NewPassword = "Next@1234567" })));
    }

    [Theory]
    [InlineData("Next@1234567", "Next@1234567", true)]
    [InlineData("Next@1234567", "different", false)]
    [InlineData("short", "short", false)]
    public void New_password_needs_12_characters_and_the_same_text_twice(string next, string confirm, bool valid)
    {
        var dto = new ChangePasswordDto { CurrentPassword = "x", NewPassword = next, ConfirmPassword = confirm };
        Assert.Equal(valid, Validator.TryValidateObject(dto, new ValidationContext(dto), null, validateAllProperties: true));
    }

    [Theory]
    [InlineData("Test Admin", "TA")]
    [InlineData("lina", "L")]
    [InlineData("Omar Ali  Hasan", "OH")]
    [InlineData("", "?")]
    public void Initials_come_from_the_first_and_last_name(string name, string expected) =>
        Assert.Equal(expected, new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, name)], "test")).Initials());

    [Theory]
    [InlineData(nameof(AdminController.UpdateProfile))]
    [InlineData(nameof(AdminController.CheckPassword))]
    [InlineData(nameof(AdminController.ChangeEmail))]
    [InlineData(nameof(AdminController.ChangePassword))]
    public void Changes_are_POST_only_and_need_the_antiforgery_token(string action)
    {
        var method = typeof(AdminController).GetMethod(action)!;
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
