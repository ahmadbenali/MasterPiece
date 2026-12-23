using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class PinService(NorthBankDbContext db, IAuthService auth, IPasswordHasher<Customer> hasher) : IPinService
{
    public const int MaxFailedTries = 5;
    public const int LockMinutes = 15;

    private IQueryable<Customer> Of(int customerId) => db.Customers.Where(c => c.CustomerId == customerId);

    public Task<bool> HasPinAsync(int customerId) => Of(customerId).AnyAsync(c => c.PinHash != null);

    public Task CreateAsync(int customerId, string pin)
    {
        var hash = hasher.HashPassword(new Customer(), pin);
        // "PinHash == null": replacing a PIN needs the password, so this must never do it
        return Of(customerId).Where(c => c.PinHash == null).ExecuteUpdateAsync(s => s.SetProperty(c => c.PinHash, hash));
    }

    public async Task<string?> ChangeAsync(int customerId, ChangePinDto dto)
    {
        if (await auth.CheckPasswordAsync(customerId, dto.CurrentPassword) is { } error) return error;

        var customer = await Of(customerId).SingleAsync();
        customer.PinHash = hasher.HashPassword(customer, dto.Pin);
        customer.PinFailedTries = 0;   // the password proved who this is, so the wait is over
        db.AuditLogs.Add(new AuditLog
        {
            UserId = customerId, Action = "ChangePin", EntityType = "Customer", EntityId = customerId.ToString(), CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();   // the PIN and the log together
        return null;
    }

    public async Task<string?> CheckAsync(int customerId, string? pin)
    {
        if (!Regex.IsMatch(pin ?? "", @"^[0-9]{4}\z")) return "Enter your 4-digit PIN.";

        // 1. count this try as wrong BEFORE checking it, in one SQL statement, so many tries at the same moment are all counted
        var now = DateTime.UtcNow;
        var since = now.AddMinutes(-LockMinutes);
        var counted = await Of(customerId)
            .Where(c => c.PinHash != null && (c.PinFailedTries < MaxFailedTries || c.PinLastTryAt == null || c.PinLastTryAt <= since))
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.PinFailedTries, c => c.PinLastTryAt == null || c.PinLastTryAt <= since ? 1 : c.PinFailedTries + 1)
                .SetProperty(c => c.PinLastTryAt, now));
        if (counted == 0) return $"Too many wrong PINs. Wait {LockMinutes} minutes, or change your PIN on the Security page.";

        // 2. check the PIN; a right one clears the count
        var hash = await Of(customerId).Select(c => c.PinHash!).SingleAsync();
        if (hasher.VerifyHashedPassword(new Customer(), hash, pin!) == PasswordVerificationResult.Failed)
            return $"Wrong PIN. After {MaxFailedTries} wrong tries, wait {LockMinutes} minutes.";
        await Of(customerId).ExecuteUpdateAsync(s => s.SetProperty(c => c.PinFailedTries, 0));
        return null;
    }
}
