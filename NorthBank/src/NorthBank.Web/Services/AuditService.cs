using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

// only reads: nobody can change or delete a row of the audit log
public class AuditService(NorthBankDbContext db) : IAuditService
{
    public const int PageSize = 25;

    public async Task<AuditPageDto> GetAsync(AuditFilterDto filter)
    {
        // the table also has what customers changed themselves (PIN, limits, card); this page is about staff
        var all = from l in db.AuditLogs
                  join u in db.Users on l.UserId equals u.UserId
                  where u.Role != "Customer"
                  select new { Log = l, u.FullName, u.Role };

        var rows = all;
        if (filter.StaffId is int staffId) rows = rows.Where(x => x.Log.UserId == staffId);
        if (!string.IsNullOrEmpty(filter.Action)) rows = rows.Where(x => x.Log.Action == filter.Action);
        if (filter.From?.ToDateTime(TimeOnly.MinValue) is { } from) rows = rows.Where(x => x.Log.CreatedAt >= from);
        if (filter.To?.ToDateTime(TimeOnly.MaxValue) is { } to) rows = rows.Where(x => x.Log.CreatedAt <= to);

        var total = await rows.CountAsync();
        var pageCount = Math.Max(1, (total + PageSize - 1) / PageSize);
        var page = Math.Clamp(filter.PageNumber, 1, pageCount);   // a wrong number in the address shows the nearest page
        var items = await rows.OrderByDescending(x => x.Log.AuditId).Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();

        // the log keeps only an id, so look up the names for this page
        List<int> Ids(params string[] types) => items.Where(x => types.Contains(x.Log.EntityType))
            .Select(x => int.TryParse(x.Log.EntityId, out var id) ? id : 0).Distinct().ToList();
        var accountIds = Ids("Account");
        var owners = await db.Accounts.Where(a => accountIds.Contains(a.AccountId)).ToDictionaryAsync(a => a.AccountId.ToString(), a => a.CustomerId);
        var userIds = Ids("User", "Agent").Concat(owners.Values).ToList();
        var names = await db.Users.Where(u => userIds.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId.ToString(), u => u.FullName);

        (string On, string? Url) Target(string type, string id) => type switch
        {
            "Transaction" => ($"Transfer {id}", $"/admin/investigation/{id}"),
            "User" when names.TryGetValue(id, out var name) => (name, $"/admin/customer/{id}"),
            "Account" when owners.TryGetValue(id, out var owner) => ($"Account of {names[owner.ToString()]}", $"/admin/customer/{owner}"),
            "Agent" when names.TryGetValue(id, out var name) => ($"Agent {name}", null),
            "FraudRule" => (id, null),   // the name of the rule
            "ContactMessage" => ($"Message {id}", null),
            _ => ($"{type} {id}", null),
        };

        return new AuditPageDto(
            items.Select(x =>
            {
                var (on, url) = Target(x.Log.EntityType, x.Log.EntityId ?? "");
                return new AuditRowDto(x.Log.CreatedAt, x.FullName, x.Role, x.Log.Action, on, url, x.Log.Details);
            }).ToList(),
            total, page, pageCount, filter,
            await db.Users.Where(u => u.Role != "Customer").OrderBy(u => u.FullName).ThenBy(u => u.UserId)
                .Select(u => new AuditStaffDto(u.UserId, u.FullName, u.Status)).ToListAsync(),
            await all.Select(x => x.Log.Action).Distinct().OrderBy(a => a).ToListAsync());
    }
}
