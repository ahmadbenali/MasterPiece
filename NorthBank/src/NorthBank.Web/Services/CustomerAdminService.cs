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
               select new AccountRowDto(a.AccountId, a.AccountNumber, a.AccountType, u.FullName, a.Balance,
                   db.SavingsPots.Where(p => p.CustomerId == a.CustomerId).Sum(p => (decimal?)p.Balance) ?? 0, a.Status)).ToListAsync());

    public Task<List<ApplicationDto>> GetApplicationsAsync() =>
        (from u in db.Users
         join c in db.Customers on u.UserId equals c.CustomerId
         where u.Status == "Pending" || u.Status == "Rejected"
         orderby u.Status, u.CreatedAt, u.UserId   // "Pending" comes before "Rejected"
         select new ApplicationDto(u.UserId, u.FullName, u.DisplayName, u.Email, u.PhoneNumber, c.DateOfBirth, c.NationalId, c.Address, c.City,
             db.Accounts.Where(a => a.CustomerId == u.UserId).Select(a => a.AccountType).FirstOrDefault(),
             c.Occupation, c.Employer, c.MonthlyIncome, u.CreatedAt, u.Status, c.RejectionReason)).ToListAsync();

    public async Task<string?> ApproveAsync(int customerId, int staffUserId, string staffRole)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var changed = await db.Users.Where(u => u.UserId == customerId && u.Role == "Customer" && (u.Status == "Pending" || u.Status == "Rejected"))
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, "Active").SetProperty(u => u.UpdatedAt, DateTime.UtcNow));
        if (changed == 0) return "Nothing changed: this customer is not waiting for approval.";

        await db.Accounts.Where(a => a.CustomerId == customerId && a.Status == "Inactive").ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, "Active"));
        await db.Customers.Where(c => c.CustomerId == customerId).ExecuteUpdateAsync(s => s.SetProperty(c => c.RejectionReason, (string?)null));
        await LogAsync("ApproveCustomer", "User", customerId, staffUserId, staffRole);
        await transaction.CommitAsync();
        return null;
    }

    public async Task<string?> RejectAsync(int customerId, string? reason, int staffUserId, string staffRole)
    {
        reason = reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > 500) return "Write a reason of up to 500 characters. The customer will see it.";

        await using var transaction = await db.Database.BeginTransactionAsync();
        var changed = await db.Users.Where(u => u.UserId == customerId && u.Role == "Customer" && u.Status == "Pending")
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, "Rejected").SetProperty(u => u.UpdatedAt, DateTime.UtcNow));
        if (changed == 0) return "Nothing changed: this customer is not waiting for approval.";

        await db.Customers.Where(c => c.CustomerId == customerId).ExecuteUpdateAsync(s => s.SetProperty(c => c.RejectionReason, reason));
        await LogAsync("RejectCustomer", "User", customerId, staffUserId, staffRole, reason);
        await transaction.CommitAsync();
        return null;
    }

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

    public const decimal MaxDailyLimit = 100_000m;

    public async Task<string?> SetDailyLimitAsync(int customerId, decimal? limit, string? reason, int managerId)
    {
        if (limit is not (>= 1 and <= MaxDailyLimit) || decimal.Round(limit.Value, 2) != limit) return $"Choose a daily limit from $1 to {MaxDailyLimit:C}.";
        reason = reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > 160) return "Write a reason of up to 160 characters.";

        await using var transaction = await db.Database.BeginTransactionAsync();   // both limits and the log row, together
        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.CustomerId == customerId);
        if (account is null) return "This customer has no account.";
        if (account.DailyWireLimit == limit) return "Nothing changed: this is already the daily limit.";
        var changed = await db.Accounts
            .Where(a => a.AccountId == account.AccountId && a.DailyWireLimit == account.DailyWireLimit)   // no other manager changed it since the line above
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.DailyWireLimit, limit));
        if (changed == 0) return "Another manager changed this limit first. Check the new limit and try again.";

        // the customer's own limits can only be stricter than the bank's
        await db.TransferLimits.Where(l => l.CustomerId == customerId && l.DailyLimit > limit).ExecuteUpdateAsync(s => s
            .SetProperty(l => l.DailyLimit, limit.Value)
            .SetProperty(l => l.PerTransferLimit, l => l.PerTransferLimit > limit ? limit.Value : l.PerTransferLimit));

        db.AuditLogs.Add(new AuditLog
        {
            UserId = managerId, Action = "ChangeDailyLimit", EntityType = "Account", EntityId = account.AccountId.ToString(),
            Details = $"{account.DailyWireLimit?.ToString("C") ?? "No limit"} → {limit:C}. Reason: {reason}", CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return null;
    }

    // only Active <-> Suspended: a Closed or Frozen account never becomes active by this button
    private static (string From, string To) Change(bool active) => active ? ("Suspended", "Active") : ("Active", "Suspended");

    private Task LogAsync(string action, string entity, int id, int staffUserId, string staffRole, string? reason = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = staffUserId, Action = action, EntityType = entity, EntityId = id.ToString(),
            Details = $"Role: {staffRole}" + (reason is null ? "" : $". Reason: {reason}"), CreatedAt = DateTime.UtcNow,
        });
        return db.SaveChangesAsync();
    }
}
