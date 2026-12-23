using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class CustomerProfileTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private async Task<T> With<T>(Func<AuthService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new AuthService(db, new PasswordHasher<User>()));
    }

    private Task Save(int id, string? name, string? phone) => With(async a =>
    {
        await a.UpdateCustomerProfileAsync(id, new CustomerProfileFormDto { DisplayName = name, Phone = phone });
        return 0;
    });

    [Fact]
    public async Task Display_name_and_phone_are_saved_and_the_full_name_stays()
    {
        var id = (await fixture.SeedCustomerAsync()).CustomerId;
        var other = (await fixture.SeedCustomerAsync()).CustomerId;

        await Save(id, " Lulu ", " +962 79 000 0000 ");
        var me = await With(a => a.GetCustomerProfileAsync(id));
        Assert.Equal(("Test Person", "Lulu", "Lulu", "+962 79 000 0000"), (me.FullName, me.DisplayName, me.ShownName, me.Phone));
        Assert.Null((await With(a => a.GetCustomerProfileAsync(other))).DisplayName);

        await Save(id, " ", "");
        me = await With(a => a.GetCustomerProfileAsync(id));
        Assert.Equal((null, "Test Person", null), (me.DisplayName, me.ShownName, me.Phone));
    }

    [Fact]
    public async Task Photo_is_saved_replaced_and_removed_for_this_customer_only()
    {
        var id = (await fixture.SeedCustomerAsync()).CustomerId;
        var other = (await fixture.SeedCustomerAsync()).CustomerId;

        Assert.Null(await With(a => a.SavePhotoAsync(id, Png)));
        Assert.Null(await With(a => a.SavePhotoAsync(id, [.. Png, 4])));

        Assert.Equal([.. Png, 4], await With(a => a.GetPhotoAsync(id)));
        Assert.True((await With(a => a.GetCustomerProfileAsync(id))).HasPhoto);
        Assert.Null(await With(a => a.GetPhotoAsync(other)));

        await With(async a => { await a.RemovePhotoAsync(id); return 0; });
        Assert.Null(await With(a => a.GetPhotoAsync(id)));
    }

    [Fact]
    public async Task A_file_that_is_not_a_small_png_is_refused()
    {
        var id = (await fixture.SeedCustomerAsync()).CustomerId;

        Assert.NotNull(await With(a => a.SavePhotoAsync(id, [])));
        Assert.NotNull(await With(a => a.SavePhotoAsync(id, "<script>alert(1)</script>"u8.ToArray())));
        Assert.NotNull(await With(a => a.SavePhotoAsync(id, [.. Png, .. new byte[AuthService.MaxPhotoBytes]])));
        Assert.Null(await With(a => a.GetPhotoAsync(id)));
    }

    [Theory]
    [InlineData("Lulu", "+962 79 000 0000", true)]
    [InlineData(null, null, true)]
    [InlineData("Lulu", "call me", false)]
    [InlineData("12345678901234567890123456789012345678901", null, false)]   // 41 letters
    public void Form_is_checked_on_the_server(string? name, string? phone, bool valid)
    {
        var dto = new CustomerProfileFormDto { DisplayName = name, Phone = phone };
        Assert.Equal(valid, Validator.TryValidateObject(dto, new ValidationContext(dto), null, validateAllProperties: true));
    }

    [Theory]
    [InlineData(nameof(CustomerController.SaveProfile))]
    [InlineData(nameof(CustomerController.SavePhoto))]
    [InlineData(nameof(CustomerController.RemovePhoto))]
    [InlineData(nameof(CustomerController.ChangePassword))]
    public void Changes_are_POST_and_need_the_antiforgery_token(string action)
    {
        var method = typeof(CustomerController).GetMethod(action)!;
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
