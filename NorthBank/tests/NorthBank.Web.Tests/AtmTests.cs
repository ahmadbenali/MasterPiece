using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class AtmTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    // 20 December 2026 is a Sunday
    [Theory]
    [InlineData("2026-12-20 08:29", false)]
    [InlineData("2026-12-20 08:30", true)]
    [InlineData("2026-12-20 14:59", true)]
    [InlineData("2026-12-20 15:00", false)]
    [InlineData("2026-12-24 10:00", true)]    // Thursday
    [InlineData("2026-12-25 10:00", false)]   // Friday
    [InlineData("2026-12-26 10:00", false)]   // Saturday
    public void A_branch_opens_Sunday_to_Thursday(string time, bool open) =>
        Assert.Equal(open, new Atm { OpensAt = new(8, 30), ClosesAt = new(15, 0), ClosedOnWeekend = true }.IsOpen(DateTime.Parse(time)));

    [Fact]
    public void Without_hours_it_is_always_open() =>
        Assert.True(new Atm().IsOpen(DateTime.Parse("2026-12-25 03:00")));

    [Fact]
    public async Task The_page_gets_the_saved_locations_in_Jordan_time()
    {
        await using var db = fixture.NewContext();
        var service = new AtmService(db);

        // Sunday 06:00 UTC is 09:00 in Jordan
        var morning = await service.GetAsync(new DateTime(2026, 12, 20, 6, 0, 0, DateTimeKind.Utc));
        Assert.Equal(8, morning.Count);
        Assert.Equal(morning.OrderBy(a => a.City).ThenBy(a => a.Name), morning);
        var central = morning.Single(a => a.Name == "Central branch");
        Assert.Equal(("Amman", true, "Sun–Thu 08:30–15:00", true), (central.City, central.IsBranch, central.Hours, central.IsOpen));
        Assert.Equal("Open 24 hours", morning.Single(a => a.Name == "Queen Alia Airport").Hours);
        Assert.False(morning.Single(a => a.Name == "Zarqa city centre").IsOpen);   // opens at 10:00

        // 13:00 UTC is 16:00 in Jordan
        var afternoon = await service.GetAsync(new DateTime(2026, 12, 20, 13, 0, 0, DateTimeKind.Utc));
        Assert.False(afternoon.Single(a => a.Name == "Central branch").IsOpen);
    }
}
