using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class SecurityService(NorthBankDbContext db, IAuthService auth) : ISecurityService
{
    public const int CookieMinutes = 30;   // a login that was quiet for longer has an expired cookie, so it is over

    public async Task<SecurityPageDto> GetAsync(int customerId, long currentSessionId)
    {
        var mine = db.LoginSessions.Where(s => s.UserId == customerId);
        var active = await OpenLogins(customerId)
            .OrderByDescending(s => s.SessionId == currentSessionId).ThenByDescending(s => s.LastSeenAt)
            .Select(s => new ActiveSessionDto(s.SessionId, s.DeviceName, s.StartedAt, s.LastSeenAt!.Value, s.SessionId == currentSessionId)).ToListAsync();
        var recent = await mine.OrderByDescending(s => s.StartedAt).ThenByDescending(s => s.SessionId).Take(10)
            .Select(s => new RecentLoginDto(s.StartedAt, s.DeviceName, s.IsSuccessful)).ToListAsync();

        var bank = await BankLimitAsync(customerId);
        var own = await db.TransferLimits.AsNoTracking().SingleOrDefaultAsync(l => l.CustomerId == customerId);
        return new SecurityPageDto(active, recent, bank, own?.DailyLimit ?? bank, own?.PerTransferLimit ?? bank);
    }

    private IQueryable<LoginSession> OpenLogins(int customerId)
    {
        var alive = DateTime.UtcNow.AddMinutes(-CookieMinutes);
        return db.LoginSessions.Where(s => s.UserId == customerId && s.IsSuccessful && s.EndedAt == null && s.LastSeenAt > alive);
    }

    // the oldest one first, so an answer about one login never hides another
    public Task<OtherLoginDto?> GetOtherLoginAsync(int customerId, long currentSessionId) => OpenLogins(customerId)
        .Where(s => s.SessionId != currentSessionId
            && s.SessionId > db.LoginSessions.Where(me => me.SessionId == currentSessionId).Select(me => me.ReviewedUpTo).FirstOrDefault())
        .OrderBy(s => s.SessionId).Select(s => new OtherLoginDto(s.SessionId, s.DeviceName, s.StartedAt)).FirstOrDefaultAsync();

    public async Task AnswerLoginAsync(int customerId, long currentSessionId, long sessionId, bool mine)
    {
        if (sessionId == currentSessionId) return;
        if (!mine)
        {
            await auth.EndSessionAsync(customerId, sessionId);
            return;
        }
        // saved on this login only: a thief who says "it's me" does not answer for the owner's devices
        await db.LoginSessions.Where(me => me.SessionId == currentSessionId && me.UserId == customerId && me.ReviewedUpTo < sessionId
                && db.LoginSessions.Any(s => s.SessionId == sessionId && s.UserId == customerId))
            .ExecuteUpdateAsync(u => u.SetProperty(me => me.ReviewedUpTo, sessionId));
    }

    public async Task<string?> SetLimitsAsync(int customerId, TransferLimitsFormDto dto)
    {
        // the bank's limit is the ceiling: a stolen login must not be able to raise it
        var bank = await BankLimitAsync(customerId);
        if (dto.PerTransferLimit < 1 || dto.DailyLimit > bank || dto.PerTransferLimit > dto.DailyLimit
            || decimal.Round(dto.DailyLimit, 2) != dto.DailyLimit || decimal.Round(dto.PerTransferLimit, 2) != dto.PerTransferLimit)
            return $"Choose limits from $1 to {bank:C}. The limit for one transfer cannot be higher than the daily limit.";
        if (await auth.CheckPasswordAsync(customerId, dto.CurrentPassword) is { } error) return error;

        var own = await db.TransferLimits.SingleOrDefaultAsync(l => l.CustomerId == customerId);
        var before = own is null ? "none" : $"{own.DailyLimit:C} a day, {own.PerTransferLimit:C} a transfer";
        if (own is null) db.TransferLimits.Add(own = new TransferLimit { CustomerId = customerId });
        own.DailyLimit = dto.DailyLimit;
        own.PerTransferLimit = dto.PerTransferLimit;
        own.UpdatedAt = DateTime.UtcNow;
        db.AuditLogs.Add(new AuditLog
        {
            UserId = customerId, Action = "ChangeTransferLimits", EntityType = "Customer", EntityId = customerId.ToString(),
            Details = $"Before: {before}. After: {own.DailyLimit:C} a day, {own.PerTransferLimit:C} a transfer", CreatedAt = own.UpdatedAt,
        });
        await db.SaveChangesAsync();   // the limits and the log together
        return null;
    }

    // 0 = the bank set no limit yet, so there is nothing the customer can choose
    private async Task<decimal> BankLimitAsync(int customerId) =>
        await db.Accounts.Where(a => a.CustomerId == customerId).Select(a => a.DailyWireLimit).SingleOrDefaultAsync() ?? 0;
}
