using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

// on its own database, because AtmTests counts the locations
public class AtmAdminTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private async Task<T> With<T>(Func<AtmService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new AtmService(db));
    }

    private static AtmFormDto Form(int id = 0, string name = "Madaba centre") => new()
    {
        AtmId = id, Name = name, City = " Madaba ", Area = "City centre", Latitude = 31.71600049m, Longitude = 35.7939m, OpensAt = new(8, 0), ClosesAt = new(20, 0),
    };

    private Task<AtmAdminRowDto?> Row(string name) => With(async s => (await s.GetForManagerAsync()).SingleOrDefault(a => a.Form.Name == name));

    private async Task<List<AuditLog>> Log(int id)
    {
        await using var db = fixture.NewContext();
        return await db.AuditLogs.Where(l => l.EntityType == "ATM" && l.EntityId == id.ToString()).OrderBy(l => l.AuditId).ToListAsync();
    }

    [Fact]
    public async Task A_location_is_added_edited_and_deleted_and_customers_see_it()
    {
        var manager = (await fixture.SeedCustomerAsync()).CustomerId;
        Assert.Null(await With(s => s.SaveAsync(Form(), manager)));
        var added = (await Row("Madaba centre"))!;
        Assert.Equal(("Madaba", 31.716m, "Every day 08:00–20:00"), (added.Form.City, added.Form.Latitude, added.Hours));

        var edit = added.Form;
        Assert.Contains("Nothing changed", await With(s => s.SaveAsync(edit, manager)));
        (edit.Name, edit.OpensAt, edit.ClosesAt, edit.IsBranch) = ("Madaba branch", null, null, true);
        Assert.Null(await With(s => s.SaveAsync(edit, manager)));
        Assert.Contains(await With(s => s.GetAsync(DateTime.UtcNow)), a => a is { Name: "Madaba branch", IsBranch: true, Hours: "Open 24 hours", IsOpen: true });

        Assert.Null(await With(s => s.DeleteAsync(edit.AtmId, manager)));
        Assert.NotNull(await With(s => s.DeleteAsync(edit.AtmId, manager)));   // a double click
        Assert.DoesNotContain(await With(s => s.GetAsync(DateTime.UtcNow)), a => a.City == "Madaba");

        var (old, now) = ("Madaba centre, City centre, Madaba (31.716, 35.7939), ATM, Every day 08:00–20:00", "Madaba branch, City centre, Madaba (31.716, 35.7939), branch, Open 24 hours");
        var log = await Log(edit.AtmId);
        Assert.Equal([("AddAtm", old), ("EditAtm", $"{old} → {now}"), ("DeleteAtm", now)], log.Select(l => (l.Action, l.Details!)));
        Assert.All(log, l => Assert.Equal(manager, l.UserId));
    }

    [Fact]
    public async Task Wrong_hours_and_unknown_locations_are_refused()
    {
        async Task Refused(string why, TimeOnly? opens, TimeOnly? closes, int id = 0)
        {
            var form = Form(id, "Refused");
            (form.OpensAt, form.ClosesAt) = (opens, closes);
            Assert.Contains(why, await With(s => s.SaveAsync(form, 1)));
        }
        await Refused("both hours", new(8, 0), null);
        await Refused("both hours", null, new(8, 0));
        await Refused("after the opening", new(8, 0), new(8, 0));
        await Refused("after the opening", new(8, 0), new(0, 0));
        await Refused("not found", null, null, id: -1);
        Assert.Null(await Row("Refused"));
    }

    [Theory]
    [InlineData("Name", 31.9, 35.9, true)]
    [InlineData(" ", 31.9, 35.9, false)]
    [InlineData("Name", 35.9, 31.9, false)]   // swapped
    [InlineData("Name", 0, 0, false)]
    public void The_form_accepts_only_places_in_Jordan_with_a_name(string name, double lat, double lon, bool good)
    {
        var form = Form(name: name);
        (form.Latitude, form.Longitude) = ((decimal)lat, (decimal)lon);
        Assert.Equal(good, Validator.TryValidateObject(form, new ValidationContext(form), null, validateAllProperties: true));
    }
}
