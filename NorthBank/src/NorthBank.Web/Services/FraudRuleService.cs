using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class FraudRuleService(NorthBankDbContext db) : IFraudRuleService
{
    private const string Stale = "Another manager changed the rules first. Nothing was saved; check the new limits and try again.";

    public async Task<FraudRulesPageDto> GetAsync() => new(
        await db.FraudRules.AsNoTracking().SingleAsync(),
        await (from l in db.AuditLogs
               where l.EntityType == "FraudRule"
               join u in db.Users on l.UserId equals u.UserId
               orderby l.AuditId descending
               select new RuleChangeDto(l.CreatedAt, l.EntityId ?? "", l.Details ?? "", u.FullName)).Take(50).ToListAsync());

    public async Task<string?> SaveAsync(FraudRulesFormDto dto, int managerId)
    {
        if (new[] { dto.HoldScore, dto.LargeAmount, dto.ManagerAmount, dto.ManagerScore }.Any(x => decimal.Round(x, 2) != x))
            return "Use no more than two decimals.";

        var rule = await db.FraudRules.SingleAsync();
        if (rule.Version != dto.Version) return Stale;

        // one log row for each limit that really changed; the page shows these rows as the history
        void Log(string name, FormattableString change) => db.AuditLogs.Add(new AuditLog
        {
            UserId = managerId, Action = "ChangeFraudRule", EntityType = "FraudRule", EntityId = name,
            Details = $"{change.ToString(CultureInfo.InvariantCulture)}. Reason: {dto.Reason.Trim()}", CreatedAt = DateTime.UtcNow,
        });
        if (rule.HoldScore != dto.HoldScore) Log("Hold score", $"{rule.HoldScore:0.00} → {dto.HoldScore:0.00}");
        if (rule.LargeAmount != dto.LargeAmount) Log("Large amount", $"${rule.LargeAmount:#,##0.00} → ${dto.LargeAmount:#,##0.00}");
        if (rule.FastTransfers != dto.FastTransfers) Log("Fast transfers", $"{rule.FastTransfers} → {dto.FastTransfers}");
        if (rule.ManagerAmount != dto.ManagerAmount) Log("Manager amount", $"${rule.ManagerAmount:#,##0.00} → ${dto.ManagerAmount:#,##0.00}");
        if (rule.ManagerScore != dto.ManagerScore) Log("Manager score", $"{rule.ManagerScore:0.00} → {dto.ManagerScore:0.00}");
        if (!db.ChangeTracker.HasChanges()) return "Nothing changed: these are already the limits.";

        rule.HoldScore = dto.HoldScore;
        rule.LargeAmount = dto.LargeAmount;
        rule.FastTransfers = dto.FastTransfers;
        rule.ManagerAmount = dto.ManagerAmount;
        rule.ManagerScore = dto.ManagerScore;
        rule.Version++;
        try
        {
            await db.SaveChangesAsync();   // the limits and the log rows are saved together, or not at all
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Stale;   // two managers saved at the same moment: the second one lost
        }
    }
}
