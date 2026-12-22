using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class CustomerAdminService(NorthBankDbContext db) : ICustomerAdminService
{
    // shortcut: loads every customer and account, add paging when there are thousands
    public async Task<ManagementDto> GetAsync() => new(
        await db.Users.Where(u => u.Role == "Customer").OrderBy(u => u.FullName).ThenBy(u => u.UserId)
            .Select(u => new CustomerRowDto(u.UserId, u.FullName, u.Email, u.Status)).ToListAsync(),
        await (from a in db.Accounts
               join u in db.Users on a.CustomerId equals u.UserId
               orderby u.FullName, a.AccountId
               select new AccountRowDto(a.AccountId, a.AccountNumber, a.AccountType, u.FullName, a.Balance, a.Status)).ToListAsync());

    public async Task<string?> SetCustomerActiveAsync(int customerId, bool active, int staffUserId, string staffRole)
    {
        var (from, to) = Change(active);
        await using var transaction = await db.Database.BeginTransactionAsync();
        // only customers: nobody can suspend an admin or a manager here
        var changed = await db.Users.Where(u => u.UserId == customerId && u.Role == "Customer" && u.Status == from)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, to).SetProperty(u => u.UpdatedAt, DateTime.UtcNow));
        if (changed == 0) return $"Nothing changed: this customer is not {from.ToLowerInvariant()}.";

        await LogAsync(active ? "ReactivateCustomer" : "SuspendCustomer", "User", customerId, staffUserId, staffRole);
        await transaction.CommitAsync();
        return null;
    }

    public async Task<string?> SetAccountActiveAsync(int accountId, bool active, int staffUserId, string staffRole)
    {
        var (from, to) = Change(active);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var changed = await db.Accounts.Where(a => a.AccountId == accountId && a.Status == from)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, to));
        if (changed == 0) return $"Nothing changed: this account is not {from.ToLowerInvariant()}.";

        await LogAsync(active ? "ReactivateAccount" : "SuspendAccount", "Account", accountId, staffUserId, staffRole);
        await transaction.CommitAsync();
        return null;
    }

    // only Active <-> Suspended: a Closed or Frozen account never becomes active by this button
    private static (string From, string To) Change(bool active) => active ? ("Suspended", "Active") : ("Active", "Suspended");

    private Task LogAsync(string action, string entity, int id, int staffUserId, string staffRole)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = staffUserId, Action = action, EntityType = entity, EntityId = id.ToString(),
            Details = $"Role: {staffRole}", CreatedAt = DateTime.UtcNow,
        });
        return db.SaveChangesAsync();
    }
}
