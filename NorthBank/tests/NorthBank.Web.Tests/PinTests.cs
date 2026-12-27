using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class PinTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private const string Password = "Right@123456";
    private readonly PasswordHasher<User> hasher = new();

    private async Task<T> With<T>(Func<PinService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new PinService(db, new AuthService(db, hasher), new PasswordHasher<Customer>()));
    }

    private Task<string?> Check(int id, string? pin) => With(s => s.CheckAsync(id, pin));
    private Task Create(int id, string pin) => With(async s => { await s.CreateAsync(id, pin); return 0; });

    private async Task<(int Id, string Email)> Seed(string? pin = "1234")
    {
        var id = (await fixture.SeedCustomerAsync()).CustomerId;
        await using var db = fixture.NewContext();
        var user = await db.Users.SingleAsync(u => u.UserId == id);
        user.PasswordHash = hasher.HashPassword(user, Password);
        await db.SaveChangesAsync();
        if (pin is not null) await Create(id, pin);
        return (id, user.Email);
    }

    private async Task<Customer> Row(int id)
    {
        await using var db = fixture.NewContext();
        return await db.Customers.AsNoTracking().SingleAsync(c => c.CustomerId == id);
    }

    [Fact]
    public async Task First_pin_is_saved_as_a_hash_and_cannot_be_replaced_without_the_password()
    {
        var (id, _) = await Seed(null);
        Assert.False(await With(s => s.HasPinAsync(id)));
        Assert.NotNull(await Check(id, "1234"));

        await Create(id, "1234");
        await Create(id, "9999");   // must change nothing

        Assert.True(await With(s => s.HasPinAsync(id)));
        Assert.DoesNotContain("1234", (await Row(id)).PinHash);
        Assert.Null(await Check(id, "1234"));
        Assert.Contains("Wrong PIN", await Check(id, "9999"));
    }

    [Fact]
    public async Task Five_wrong_pins_block_sending_for_15_minutes_but_not_the_login()
    {
        var (id, email) = await Seed();
        for (var i = 0; i < 5; i++) Assert.Contains("Wrong PIN", await Check(id, "0000"));
        Assert.Contains("Too many", await Check(id, "1234"));   // even the right one

        await using var db = fixture.NewContext();
        Assert.NotNull((await new AuthService(db, hasher).LoginAsync(new LoginDto { Email = email, Password = Password })).User);

        await db.Customers.Where(c => c.CustomerId == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.PinLastTryAt, DateTime.UtcNow.AddMinutes(-16)));
        Assert.Contains("Wrong PIN", await Check(id, "0000"));   // the wait is over and the count starts again
        Assert.Equal(1, (await Row(id)).PinFailedTries);
        Assert.Null(await Check(id, "1234"));
        Assert.Equal(0, (await Row(id)).PinFailedTries);
    }

    [Fact]
    public async Task Wrong_pins_at_the_same_moment_are_all_counted()
    {
        var (id, _) = await Seed();
        var answers = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Check(id, "0000")));
        Assert.Equal(5, answers.Count(a => a!.Contains("Wrong PIN")));
        Assert.Equal(7, answers.Count(a => a!.Contains("Too many")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("12345")]
    [InlineData("12a4")]
    [InlineData("1234\n")]
    [InlineData("١٢٣٤")]
    public async Task Something_that_is_not_4_numbers_is_refused_and_not_counted(string? pin)
    {
        var (id, _) = await Seed();
        Assert.Contains("4-digit", await Check(id, pin));
        Assert.Equal(0, (await Row(id)).PinFailedTries);

        var dto = new CreatePinDto { Pin = pin!, ConfirmPin = pin! };
        Assert.False(Validator.TryValidateObject(dto, new ValidationContext(dto), null, true));
    }

    [Fact]
    public async Task Changing_the_pin_needs_the_password_ends_the_wait_and_is_logged()
    {
        var (id, _) = await Seed();
        for (var i = 0; i < 5; i++) await Check(id, "0000");

        Assert.Contains("Wrong current password", await With(s => s.ChangeAsync(id, new ChangePinDto { Pin = "5678", ConfirmPin = "5678", CurrentPassword = "wrong" })));
        Assert.Contains("Too many", await Check(id, "5678"));

        Assert.Null(await With(s => s.ChangeAsync(id, new ChangePinDto { Pin = "5678", ConfirmPin = "5678", CurrentPassword = Password })));
        Assert.Null(await Check(id, "5678"));
        Assert.NotNull(await Check(id, "1234"));

        await using var db = fixture.NewContext();
        var log = await db.AuditLogs.SingleAsync(l => l.UserId == id && l.Action == "ChangePin");
        Assert.Null(log.Details);
    }

    [Theory]
    [InlineData(null, "Transfer", "CreatePin")]
    [InlineData(null, "Index", "CreatePin")]
    [InlineData(null, "CreatePin", null)]
    [InlineData("1234", "CreatePin", "Index")]
    [InlineData("1234", "Transfer", null)]
    public async Task Without_a_pin_only_the_create_page_opens(string? pin, string action, string? sentTo)
    {
        var (id, _) = await Seed(pin);
        await using var db = fixture.NewContext();
        var pins = new PinService(db, new AuthService(db, hasher), new PasswordHasher<Customer>());
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.ToString())], "test")) };
        var controller = new CustomerController(null!, null!, null!, null!, null!, null!, null!, null!, null!, pins, null!, null!) { ControllerContext = new() { HttpContext = http } };
        var descriptor = new ActionDescriptor { RouteValues = new Dictionary<string, string?> { ["action"] = action } };
        var context = new ActionExecutingContext(new ActionContext(http, new RouteData(), descriptor), [], new Dictionary<string, object?>(), controller);
        var ran = false;

        await controller.OnActionExecutionAsync(context, () => { ran = true; return Task.FromResult<ActionExecutedContext>(null!); });

        Assert.Equal(sentTo is null, ran);
        Assert.Equal(sentTo, (context.Result as RedirectToActionResult)?.ActionName);
    }

    [Theory]
    [InlineData(nameof(CustomerController.CreatePin))]
    [InlineData(nameof(CustomerController.ChangePin))]
    [InlineData(nameof(CustomerController.CheckPassword))]
    [InlineData(nameof(CustomerController.SetFavorite))]
    public void Changes_are_POST_and_need_the_antiforgery_token(string action)
    {
        var method = typeof(CustomerController).GetMethods().Single(m => m.Name == action && m.GetParameters().Length > 0);
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
