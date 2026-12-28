using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class FraudReviewService(NorthBankDbContext db) : IFraudReviewService
{
    private const int RulesModelId = 1;   // the seeded "Rules" row in FraudModels

    private IQueryable<Transaction> Held() =>
        db.Transactions.Where(t => t.Status == "OnHold" && t.Direction == "Debit" && t.TransactionType == "Transfer");

    public Task<List<HeldTransferDto>> GetHeldAsync() => ReviewRowsAsync(Held().OrderBy(t => t.CreatedAt));

    // sent transfers the rules scored Medium or High, whatever happened to them after
    private IQueryable<Transaction> Flagged() =>
        db.Transactions.Where(t => t.Direction == "Debit" && t.TransactionType == "Transfer"
            && db.FraudAssessments.Any(a => a.TransactionId == t.TransactionId && a.ModelId == RulesModelId
                && (a.RiskLevel == "Medium" || a.RiskLevel == "High")));

    // a transfer between two NorthBank accounts is two rows; the receiver's Credit is the same money, so skip it.
    // A move into or out of a savings pot never leaves the customer, so staff do not watch it.
    private IQueryable<Transaction> Movements() =>
        db.Transactions.Where(t => !(t.TransactionType == "Transfer" && t.Direction == "Credit") && t.PotId == null);

    public async Task<MenuCountsDto> GetMenuCountsAsync() =>
        new(await Movements().CountAsync(), await Flagged().CountAsync(), await db.ContactMessages.CountAsync(m => m.HandledAt == null));

    public async Task<TransferCaseDto?> GetCaseAsync(long id)
    {
        // every held transfer, highest rule score first; the oldest one first when scores are equal
        var queue = await (from t in Held()
                           join r in db.FraudAssessments.Where(x => x.ModelId == RulesModelId) on t.TransactionId equals r.TransactionId into rulesRows
                           from r in rulesRows.DefaultIfEmpty()
                           orderby r.RiskScore descending, t.CreatedAt, t.TransactionId
                           select t.TransactionId).ToListAsync();
        var place = queue.IndexOf(id);   // -1 = not on hold

        var row = await (from t in db.Transactions.AsNoTracking()
                         where t.TransactionId == id && t.Direction == "Debit" && t.TransactionType == "Transfer"
                         join a in db.Accounts on t.AccountId equals a.AccountId
                         join u in db.Users on a.CustomerId equals u.UserId
                         join b in db.Beneficiaries on t.BeneficiaryId equals b.BeneficiaryId into recipients
                         from b in recipients.DefaultIfEmpty()
                         select new { Transfer = t, a.AccountNumber, u.UserId, u.FullName, Recipient = b })
            .SingleOrDefaultAsync();
        if (row is null) return null;
        var transfer = row.Transfer;

        var rules = await db.FraudAssessments.AsNoTracking().Include(a => a.Factors)
            .SingleOrDefaultAsync(a => a.TransactionId == id && a.ModelId == RulesModelId);
        var opinions = await (from a in db.FraudAssessments
                              join m in db.FraudModels on a.ModelId equals m.ModelId
                              where a.TransactionId == id && a.ModelId != RulesModelId
                              orderby a.ModelId
                              select new ModelOpinionDto(m.Name, a.RiskScore, a.RiskLevel, a.Reasoning ?? "")).ToListAsync();

        var summary = await db.AiSummaries.Where(s => s.TransactionId == id)
            .Select(s => new OpinionSummaryDto(s.Text, s.Model)).SingleOrDefaultAsync();

        var dayBefore = transfer.CreatedAt.AddHours(-24);
        var logins = await db.LoginSessions
            .Where(s => s.UserId == row.UserId && s.StartedAt >= dayBefore && s.StartedAt <= transfer.CreatedAt)
            .OrderByDescending(s => s.StartedAt).Take(10)
            .Select(s => new CaseLoginDto(s.StartedAt, s.IsSuccessful)).ToListAsync();
        logins.Reverse();   // the newest 10, shown oldest first

        var entityId = transfer.TransactionId.ToString();
        var decision = await (from l in db.AuditLogs
                              where l.EntityType == "Transaction" && l.EntityId == entityId
                                  && (l.Action == "ApproveTransfer" || l.Action == "RejectTransfer")
                              join u in db.Users on l.UserId equals u.UserId
                              select new { u.FullName, l.CreatedAt }).FirstOrDefaultAsync();

        var answer = await db.CustomerConfirmations.Where(c => c.TransactionId == id).Select(c => c.Response).SingleOrDefaultAsync();

        var @case = await (from alert in db.FraudAlerts
                           where alert.TransactionId == id
                           join u in db.Users on alert.AssignedTo equals u.UserId into staff
                           from u in staff.DefaultIfEmpty()
                           select new { alert.AlertId, alert.CombinedRiskScore, alert.AssignedTo, Name = u == null ? null : u.FullName }).SingleOrDefaultAsync();

        var limits = await db.FraudRules.AsNoTracking().SingleAsync();

        return new TransferCaseDto(transfer.TransactionId, transfer.TransactionRef, transfer.CreatedAt, transfer.Status,
            transfer.Amount, transfer.Rail ?? "", row.UserId, row.FullName, row.AccountNumber,
            transfer.CounterpartyName ?? "", row.Recipient?.AccountOrIban ?? "", row.Recipient?.BankName ?? "",
            rules?.RiskScore, rules?.RiskLevel,
            rules?.Factors.Select(f => new RiskFactor(f.FactorName, f.Weight)).ToList() ?? [],
            rules?.Features is string json ? JsonSerializer.Deserialize<RiskFacts>(json) : null,
            opinions, logins, answer,
            @case?.AlertId, @case is not null && limits.NeedsManager(transfer.Amount, @case.CombinedRiskScore), @case?.AssignedTo, @case?.Name,
            decision?.FullName, decision?.CreatedAt,
            place < 0 ? null : new CaseQueueDto(place + 1, queue.Count,
                place > 0 ? queue[place - 1] : null, place < queue.Count - 1 ? queue[place + 1] : null), summary);
    }

    public async Task<OverviewDto> GetOverviewAsync()
    {
        var today = DateTime.UtcNow.Date;
        var firstDay = today.AddDays(-6);

        var byDay = await Movements().Where(t => t.CreatedAt >= firstDay)
            .GroupBy(t => t.CreatedAt.Date).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        var byStatus = await Movements()
            .GroupBy(t => t.Status).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        var decisions = await db.AuditLogs
            .Where(l => l.CreatedAt >= today && (l.Action == "ApproveTransfer" || l.Action == "RejectTransfer"))
            .GroupBy(l => l.Action).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        var flagged = await Flagged().CountAsync();
        var high = await Flagged().CountAsync(t => db.FraudAssessments.Any(a =>
            a.TransactionId == t.TransactionId && a.ModelId == RulesModelId && a.RiskLevel == "High"));
        var held = await GetHeldAsync();   // oldest first

        return new OverviewDto(
            Enumerable.Range(0, 7).Select(i => byDay.GetValueOrDefault(firstDay.AddDays(i))).ToList(),
            byStatus.GetValueOrDefault("Completed"), held.Count, byStatus.GetValueOrDefault("Blocked"),
            high, flagged - high,
            decisions.GetValueOrDefault("ApproveTransfer"), decisions.GetValueOrDefault("RejectTransfer"),
            held.MaxBy(t => t.Score), held.FirstOrDefault()?.CreatedAt,
            await GetStreamAsync(5));
    }

    public async Task<ReportDto> GetReportAsync()
    {
        // every score, with what staff decided about that transfer: Confirmed = rejected, Cleared = approved, null = never held
        var scores = await (from a in db.FraudAssessments
                            join alert in db.FraudAlerts on a.TransactionId equals alert.TransactionId into alerts
                            from alert in alerts.DefaultIfEmpty()
                            group a by new { a.ModelId, a.RiskLevel, Decision = alert == null ? null : alert.Status } into g
                            select new { g.Key.ModelId, IsFlag = g.Key.RiskLevel != "Low", g.Key.Decision, Count = g.Count() })
            .ToListAsync();
        var models = await db.FraudModels.Where(m => m.IsActive).OrderBy(m => m.ModelId).ToListAsync();
        var rules = scores.Where(s => s.ModelId == RulesModelId).ToList();

        var tomorrow = DateTime.UtcNow.Date.AddDays(1);
        var start = tomorrow.AddDays(-28);
        var recent = await (from t in Flagged()
                            where t.CreatedAt >= start
                            join alert in db.FraudAlerts on t.TransactionId equals alert.TransactionId into alerts
                            from alert in alerts.DefaultIfEmpty()
                            select new { t.CreatedAt, Decision = alert == null ? null : alert.Status }).ToListAsync();

        return new ReportDto(
            rules.Sum(s => s.Count), rules.Where(s => s.IsFlag).Sum(s => s.Count),
            rules.Where(s => s.Decision == "Confirmed").Sum(s => s.Count),
            rules.Where(s => s.Decision == "Cleared").Sum(s => s.Count),
            await Held().CountAsync(),
            Enumerable.Range(0, 4).Select(i =>
            {
                var from = start.AddDays(7 * i);
                var week = recent.Where(t => t.CreatedAt >= from && t.CreatedAt < from.AddDays(7)).ToList();
                return new ReportWeekDto(from, from.AddDays(6), week.Count,
                    week.Count(t => t.Decision == "Confirmed"), week.Count(t => t.Decision == "Cleared"));
            }).ToList(),
            models.Select(m =>
            {
                var own = scores.Where(s => s.ModelId == m.ModelId).ToList();
                var decided = own.Where(s => s.Decision is "Confirmed" or "Cleared").ToList();
                return new ReportModelDto(m.ModelId == RulesModelId ? "Bank rules" : m.Name, own.Sum(s => s.Count), own.Where(s => s.IsFlag).Sum(s => s.Count),
                    decided.Sum(s => s.Count), decided.Where(s => s.IsFlag == (s.Decision == "Confirmed")).Sum(s => s.Count));
            }).ToList(),
            await (from l in db.AuditLogs
                   join u in db.Users on l.UserId equals u.UserId
                   where u.Role != "Customer"   // customers' own changes (PIN, limits, card) are in this table too
                   orderby l.AuditId descending
                   select new StaffActionDto(l.CreatedAt, u.FullName, l.Action, l.EntityType, l.EntityId ?? "")).Take(20).ToListAsync());
    }

    public Task<List<HeldTransferDto>> GetFlaggedAsync(int take) => ReviewRowsAsync(
        Flagged().OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.TransactionId).Take(take));

    public Task<List<HeldTransferDto>> GetCaseListAsync(int take) => ReviewRowsAsync(
        Flagged().OrderBy(t => t.Status == "OnHold" ? 0 : 1).ThenByDescending(t => t.CreatedAt).ThenByDescending(t => t.TransactionId).Take(take));

    // the rows for Held and Flagged: sender, rule score and reasons, and what each LLM said
    private async Task<List<HeldTransferDto>> ReviewRowsAsync(IQueryable<Transaction> query)
    {
        var held = await query.AsNoTracking().ToListAsync();
        var ids = held.Select(t => t.TransactionId).ToList();
        var accountIds = held.Select(t => t.AccountId).ToList();

        var assessments = await db.FraudAssessments.AsNoTracking().Include(a => a.Factors)
            .Where(a => ids.Contains(a.TransactionId) && a.ModelId == RulesModelId)
            .ToDictionaryAsync(a => a.TransactionId);
        var senders = await (from a in db.Accounts
                             join u in db.Users on a.CustomerId equals u.UserId
                             where accountIds.Contains(a.AccountId)
                             select new { a.AccountId, u.FullName })
            .ToDictionaryAsync(x => x.AccountId, x => x.FullName);

        // what the LLMs said (ModelId 2 and up), if they answered yet
        var opinions = (await (from a in db.FraudAssessments.AsNoTracking()
                               join m in db.FraudModels on a.ModelId equals m.ModelId
                               where ids.Contains(a.TransactionId) && a.ModelId != RulesModelId
                               orderby a.ModelId
                               select new { a.TransactionId, Opinion = new ModelOpinionDto(m.Name, a.RiskScore, a.RiskLevel, a.Reasoning ?? "") })
                .ToListAsync())
            .GroupBy(x => x.TransactionId).ToDictionary(g => g.Key, g => (IReadOnlyList<ModelOpinionDto>)g.Select(x => x.Opinion).ToList());

        return held.Select(t =>
        {
            var assessment = assessments.GetValueOrDefault(t.TransactionId);
            return new HeldTransferDto(t.TransactionId, t.CreatedAt, senders.GetValueOrDefault(t.AccountId, ""),
                t.CounterpartyName ?? "", t.Amount, assessment?.RiskScore ?? 0, assessment?.RiskLevel ?? "",
                string.Join(", ", assessment?.Factors.Select(f => f.FactorName) ?? []),
                opinions.GetValueOrDefault(t.TransactionId) ?? [], t.Status);
        }).ToList();
    }

    public async Task<List<StreamRowDto>> GetStreamAsync(int take) =>
        await (from t in Movements().AsNoTracking()
               join a in db.Accounts on t.AccountId equals a.AccountId
               join u in db.Users on a.CustomerId equals u.UserId
               join r in db.FraudAssessments.Where(x => x.ModelId == RulesModelId) on t.TransactionId equals r.TransactionId into rules
               from r in rules.DefaultIfEmpty()
               orderby t.CreatedAt descending, t.TransactionId descending
               select new StreamRowDto(t.TransactionId, t.AccountId, t.TransactionRef, t.CreatedAt, u.FullName,
                   t.TransactionType, t.Rail ?? "", t.Amount, t.Status, r == null ? null : r.RiskScore, r == null ? null : r.RiskLevel))
            .Take(take).ToListAsync();

    public Task<string?> ApproveAsync(long transactionId, int reviewerUserId, string reviewerRole, string? reason) =>
        DecideAsync(transactionId, reviewerUserId, reviewerRole, reason, approve: true);

    public Task<string?> RejectAsync(long transactionId, int reviewerUserId, string reviewerRole, string? reason) =>
        DecideAsync(transactionId, reviewerUserId, reviewerRole, reason, approve: false);

    private async Task<string?> DecideAsync(long id, int reviewerUserId, string reviewerRole, string? reason, bool approve)
    {
        if (CaseNote.Clean(reason) is not string why) return "Write a reason of up to 1,000 characters.";

        var now = DateTime.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            // 1. claim the transfer: only ONE person can change it from OnHold, so a double click or
            //    two reviewers at the same moment cannot move the money twice
            var claimed = await Held().Where(t => t.TransactionId == id).ExecuteUpdateAsync(s => s
                .SetProperty(t => t.Status, approve ? "Completed" : "Blocked")
                .SetProperty(t => t.CompletedAt, approve ? now : (DateTime?)null));
            if (claimed == 0) return "This transfer was already decided, or it was not found.";

            var row = await db.Transactions.AsNoTracking().SingleAsync(t => t.TransactionId == id);
            var alert = await db.FraudAlerts.AsNoTracking().SingleAsync(a => a.TransactionId == id);
            // an agent decides only a case they took, and never the biggest risks; a manager decides any case.
            // Returning here undoes the claim above.
            if (reviewerRole != "Manager")
            {
                var limits = await db.FraudRules.AsNoTracking().SingleAsync();
                if (limits.NeedsManager(row.Amount, alert.CombinedRiskScore)) return "Only a manager can decide this transfer, because the amount or the risk is very high.";
                if (alert.AssignedTo is null) return "Take this case first, then decide.";
                if (alert.AssignedTo != reviewerUserId) return "Somebody else is working on this case. Only they or a manager can decide it.";
            }

            var senderId = await db.Accounts.Where(a => a.AccountId == row.AccountId).Select(a => a.CustomerId).SingleAsync();

            if (approve)
            {
                // 2a. pay the receiver (a NorthBank account), only if it can receive money
                if (row.CounterAccountId is int receiverId)
                {
                    var paid = await db.Accounts.Where(a => a.AccountId == receiverId && a.Status == "Active")
                        .ExecuteUpdateAsync(s => s.SetProperty(a => a.Balance, a => a.Balance + row.Amount));
                    if (paid == 0) return "The receiver cannot receive money, so the transfer stays on hold.";

                    var senderName = await (from a in db.Accounts
                                            join u in db.Users on a.CustomerId equals u.UserId
                                            where a.AccountId == row.AccountId
                                            select u.FullName).SingleAsync();
                    db.Transactions.Add(new Transaction
                    {
                        TransactionRef = "TC-" + row.TransactionRef[3..],
                        AccountId = receiverId,
                        CounterAccountId = row.AccountId,
                        Direction = "Credit",
                        TransactionType = "Transfer",
                        Rail = "Internal",
                        Amount = row.Amount,
                        Description = $"Transfer from {senderName}",
                        CounterpartyName = senderName,
                        Status = "Completed",
                        CreatedAt = now,
                        CompletedAt = now,
                    });
                    var receiverCustomerId = await db.Accounts.Where(a => a.AccountId == receiverId).Select(a => a.CustomerId).SingleAsync();
                    db.Notifications.Add(Notification.For(receiverCustomerId, $"You received {row.Amount:C} from {senderName}."));
                }
            }
            else
            {
                // 2b. give the money back to the sender. No "Active" check: a frozen account still gets its money back.
                var refunded = await db.Accounts.Where(a => a.AccountId == row.AccountId)
                    .ExecuteUpdateAsync(s => s.SetProperty(a => a.Balance, a => a.Balance + row.Amount));
                if (refunded != 1) return "The sender's account was not found.";

                // every balance change has its own row, so the refund gets one
                db.Transactions.Add(new Transaction
                {
                    TransactionRef = "RV-" + row.TransactionRef[3..],
                    AccountId = row.AccountId,
                    CounterAccountId = row.CounterAccountId,
                    Direction = "Credit",
                    TransactionType = "Refund",
                    Rail = row.Rail,
                    Amount = row.Amount,
                    Description = $"Refund: {row.Description}",
                    CounterpartyName = row.CounterpartyName,
                    Status = "Completed",
                    CreatedAt = now,
                    CompletedAt = now,
                });

                // the person who asked for this money (Request money) hears that it is not coming, and not why
                if (await db.MoneyRequests.Where(r => r.TransactionRef == row.TransactionRef).Select(r => (int?)r.RequesterId).SingleOrDefaultAsync() is int requesterId)
                    db.Notifications.Add(Notification.For(requesterId, $"Your request for {row.Amount:C} was not paid.", "/customer/requests"));
            }

            // the customer never sees why: that would teach a fraudster the rules
            db.Notifications.Add(Notification.For(senderId, approve
                ? $"Your transfer of {row.Amount:C} to {row.CounterpartyName} was approved."
                : $"Your transfer of {row.Amount:C} to {row.CounterpartyName} was not approved, and the money is back in your account."));

            // 3. close the alert and write who decided, and why
            await db.FraudAlerts.Where(a => a.TransactionId == id)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, approve ? "Cleared" : "Confirmed"));
            db.CaseNotes.Add(new CaseNote
            {
                AlertId = alert.AlertId,
                UserId = reviewerUserId, Text = why, IsDecision = true, CreatedAt = now,
            });
            db.AuditLogs.Add(new AuditLog
            {
                UserId = reviewerUserId,
                Action = approve ? "ApproveTransfer" : "RejectTransfer",
                EntityType = "Transaction",
                EntityId = id.ToString(),
                Details = $"Role: {reviewerRole}",
                CreatedAt = now,
            });
            await db.SaveChangesAsync();

            await transaction.CommitAsync();
            return null;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return "This transfer was already decided.";
        }
        catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 1205 })
        {
            return "The bank was busy. Please try again.";   // SQL stopped this to avoid a deadlock
        }
        // returning early without CommitAsync undoes everything above, including the claim in step 1
    }
}
