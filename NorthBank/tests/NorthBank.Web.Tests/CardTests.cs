using System.Reflection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class CardTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private const string Password = "Right@123456";
    private readonly PasswordHasher<User> hasher = new();

    private async Task<int> Register(string name = "Lina Saleh")
    {
        await using var db = fixture.NewContext();
        var email = $"{Guid.NewGuid():N}@test.local";
        Assert.Null(await new AuthService(db, hasher).RegisterAsync(ApplicationTests.Form(email, name)));
        return await db.Users.Where(u => u.Email == email).Select(u => u.UserId).SingleAsync();
    }

    private async Task<T> With<T>(Func<CardService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new CardService(db, new AuthService(db, hasher)));
    }

    private async Task<CardDto> Card(int id) => (await With(s => s.GetAsync(id)))!;

    private Task<string?> Save(int id, bool online, bool contactless, decimal limit, string password = Password) =>
        With(s => s.SaveSettingsAsync(id, new CardSettingsFormDto { OnlinePayments = online, Contactless = contactless, DailyLimit = limit, CurrentPassword = password }));

    private async Task<List<string>> Logs(int id)
    {
        await using var db = fixture.NewContext();
        return await db.AuditLogs.Where(l => l.UserId == id && l.EntityType == "Card").OrderBy(l => l.AuditId).Select(l => l.Action + (l.Details == null ? "" : ": " + l.Details)).ToListAsync();
    }

    [Fact]
    public async Task Signing_up_gives_one_active_card()
    {
        var card = await Card(await Register());

        Assert.Matches("^[0-9]{4}$", card.Last4);
        Assert.Equal(("Lina Saleh", false, true, true, 2500m), (card.HolderName, card.IsFrozen, card.OnlinePayments, card.Contactless, card.DailyLimit));
        Assert.Equal(DateTime.UtcNow.Year + 4, card.ExpiresOn.Year);
        Assert.Equal(1, card.ExpiresOn.AddDays(1).Day);   // works until the last day of the month
    }

    [Fact]
    public async Task Freeze_is_immediate_and_unfreeze_needs_the_password()
    {
        var id = await Register();
        var other = await Register();

        Assert.Null(await With(s => s.FreezeAsync(id)));
        Assert.Null(await With(s => s.FreezeAsync(id)));   // twice is fine and logged once
        Assert.True((await Card(id)).IsFrozen);
        Assert.False((await Card(other)).IsFrozen);

        Assert.NotNull(await With(s => s.UnfreezeAsync(id, null)));
        Assert.NotNull(await With(s => s.UnfreezeAsync(id, "wrong")));
        Assert.True((await Card(id)).IsFrozen);

        Assert.Null(await With(s => s.UnfreezeAsync(id, Password)));
        Assert.False((await Card(id)).IsFrozen);
        Assert.Equal(["FreezeCard", "UnfreezeCard"], await Logs(id));
    }

    [Fact]
    public async Task Settings_need_the_password_and_change_only_my_card()
    {
        var id = await Register();
        var other = await Register();

        Assert.Contains("Wrong current password", await Save(id, false, false, 100, "wrong"));
        Assert.True((await Card(id)).OnlinePayments);

        Assert.Null(await Save(id, false, true, 100.50m));
        var card = await Card(id);
        Assert.Equal((false, true, 100.50m), (card.OnlinePayments, card.Contactless, card.DailyLimit));
        Assert.Equal(2500m, (await Card(other)).DailyLimit);
        Assert.Equal(["ChangeCardSettings: Before: online on, contactless on, $2,500.00 a day. After: online off, contactless on, $100.50 a day"], await Logs(id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(2500.01)]
    [InlineData(10.001)]
    public async Task Bad_limits_are_refused(decimal limit) =>
        Assert.Contains("Choose a daily limit", await Save(await Register(), true, true, limit));

    [Fact]
    public async Task Without_a_card_nothing_breaks()
    {
        var id = (await fixture.SeedCustomerAsync()).CustomerId;   // an account without a card
        Assert.Null(await With(s => s.GetAsync(id)));
        Assert.Equal("You have no card yet.", await With(s => s.FreezeAsync(id)));
    }

    [Theory]
    [InlineData(nameof(CustomerController.FreezeCard))]
    [InlineData(nameof(CustomerController.UnfreezeCard))]
    [InlineData(nameof(CustomerController.SaveCardSettings))]
    public void Changes_are_POST_and_need_the_antiforgery_token(string action)
    {
        var method = typeof(CustomerController).GetMethod(action)!;
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
