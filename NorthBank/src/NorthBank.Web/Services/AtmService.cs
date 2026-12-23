using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class AtmService(NorthBankDbContext db) : IAtmService
{
    // shortcut: every location is in Jordan (UTC+3 all year), use a time zone per location if the bank opens abroad
    private const int JordanOffsetHours = 3;

    public async Task<List<AtmDto>> GetAsync(DateTime utcNow)
    {
        var jordanTime = utcNow.AddHours(JordanOffsetHours);
        var atms = await db.Atms.AsNoTracking().OrderBy(a => a.City).ThenBy(a => a.Name).ToListAsync();
        return atms.Select(a => new AtmDto(a.Name, a.City, a.Area, a.Latitude, a.Longitude, a.IsBranch, Hours(a), a.IsOpen(jordanTime))).ToList();
    }

    private static string Hours(Atm a)
    {
        var days = a.ClosedOnWeekend ? "Sun–Thu" : "Every day";
        return a.OpensAt is null ? (a.ClosedOnWeekend ? $"{days}, 24 hours" : "Open 24 hours") : $"{days} {a.OpensAt:HH:mm}–{a.ClosesAt:HH:mm}";
    }
}
