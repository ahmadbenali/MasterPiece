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

    public async Task<List<AtmAdminRowDto>> GetForManagerAsync() =>
        (await db.Atms.AsNoTracking().OrderBy(a => a.City).ThenBy(a => a.Name).ToListAsync()).Select(a => new AtmAdminRowDto(new AtmFormDto
        {
            AtmId = a.AtmId, Name = a.Name, City = a.City, Area = a.Area, Latitude = a.Latitude, Longitude = a.Longitude,
            IsBranch = a.IsBranch, OpensAt = a.OpensAt, ClosesAt = a.ClosesAt, ClosedOnWeekend = a.ClosedOnWeekend,
        }, Hours(a))).ToList();

    public async Task<string?> SaveAsync(AtmFormDto dto, int managerId)
    {
        if (dto.OpensAt is null != dto.ClosesAt is null) return "Fill in both hours, or leave both empty for 24 hours.";
        if (dto.OpensAt >= dto.ClosesAt) return "The closing time must be after the opening time. For midnight, use 23:59.";

        var atm = dto.AtmId == 0 ? new Atm() : await db.Atms.SingleOrDefaultAsync(a => a.AtmId == dto.AtmId);
        if (atm is null) return "This location was not found.";
        var before = Describe(atm);
        atm.Name = dto.Name.Trim();
        atm.City = dto.City.Trim();
        atm.Area = dto.Area.Trim();
        atm.Latitude = decimal.Round(dto.Latitude, 6);
        atm.Longitude = decimal.Round(dto.Longitude, 6);
        atm.IsBranch = dto.IsBranch;
        atm.OpensAt = dto.OpensAt;
        atm.ClosesAt = dto.ClosesAt;
        atm.ClosedOnWeekend = dto.ClosedOnWeekend;
        if (dto.AtmId == 0) db.Atms.Add(atm);
        else if (!db.ChangeTracker.HasChanges()) return "Nothing changed.";

        await using var transaction = await db.Database.BeginTransactionAsync();   // the location and the log row, together
        await db.SaveChangesAsync();   // SQL fills atm.AtmId
        await LogAsync(dto.AtmId == 0 ? "AddAtm" : "EditAtm", atm.AtmId, managerId, dto.AtmId == 0 ? Describe(atm) : $"{before} → {Describe(atm)}");
        await transaction.CommitAsync();
        return null;
    }

    public async Task<string?> DeleteAsync(int atmId, int managerId)
    {
        var atm = await db.Atms.AsNoTracking().SingleOrDefaultAsync(a => a.AtmId == atmId);
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (atm is null || await db.Atms.Where(a => a.AtmId == atmId).ExecuteDeleteAsync() == 0) return "Nothing changed: this location was already deleted.";
        await LogAsync("DeleteAtm", atmId, managerId, Describe(atm));   // the row is gone, so the log keeps its details
        await transaction.CommitAsync();
        return null;
    }

    private static string Describe(Atm a) => FormattableString.Invariant(
        $"{a.Name}, {a.Area}, {a.City} ({a.Latitude:0.######}, {a.Longitude:0.######}), {(a.IsBranch ? "branch" : "ATM")}, {Hours(a)}");

    private Task LogAsync(string action, int atmId, int managerId, string details)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = managerId, Action = action, EntityType = "ATM", EntityId = atmId.ToString(), Details = details, CreatedAt = DateTime.UtcNow,
        });
        return db.SaveChangesAsync();
    }

    private static string Hours(Atm a)
    {
        var days = a.ClosedOnWeekend ? "Sun–Thu" : "Every day";
        return a.OpensAt is null ? (a.ClosedOnWeekend ? $"{days}, 24 hours" : "Open 24 hours") : $"{days} {a.OpensAt:HH:mm}–{a.ClosesAt:HH:mm}";
    }
}
