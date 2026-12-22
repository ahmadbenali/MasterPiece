using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public class CaseService(NorthBankDbContext db) : ICaseService
{
    public async Task<CasesDto> GetAsync()
    {
        // same order as Previous and Next on the case pages: highest score first, then the oldest
        var open = await (from alert in db.FraudAlerts
                          join t in db.Transactions on alert.TransactionId equals t.TransactionId
                          where t.Status == "OnHold"
                          join a in db.Accounts on t.AccountId equals a.AccountId
                          join customer in db.Users on a.CustomerId equals customer.UserId
                          join c in db.CustomerConfirmations on t.TransactionId equals c.TransactionId into answers
                          from c in answers.DefaultIfEmpty()
                          join s in db.Users on alert.AssignedTo equals s.UserId into staff
                          from s in staff.DefaultIfEmpty()
                          orderby alert.CombinedRiskScore descending, t.CreatedAt, t.TransactionId
                          select new OpenCaseDto(alert.AlertId, t.TransactionId, customer.FullName, t.Amount, t.CounterpartyName ?? "",
                              alert.CombinedRiskScore, alert.FlaggedAt, c == null ? null : c.Response,
                              alert.AssignedTo, s == null ? null : s.FullName)).ToListAsync();

        var decisions = db.AuditLogs.Where(l => l.EntityType == "Transaction"
            && (l.Action == "ApproveTransfer" || l.Action == "RejectTransfer"));
        var closed = await (from l in decisions
                            join t in db.Transactions on l.EntityId equals t.TransactionId.ToString()
                            join alert in db.FraudAlerts on t.TransactionId equals alert.TransactionId
                            join a in db.Accounts on t.AccountId equals a.AccountId
                            join customer in db.Users on a.CustomerId equals customer.UserId
                            join s in db.Users on l.UserId equals s.UserId
                            orderby l.AuditId descending
                            select new ClosedCaseDto(alert.AlertId, t.TransactionId, customer.FullName, t.Amount, t.Status, s.FullName, l.CreatedAt))
            .Take(20).ToListAsync();

        var today = DateTime.UtcNow.Date;
        return new CasesDto(open, closed, await decisions.CountAsync(l => l.CreatedAt >= today));
    }

    public async Task<string?> TakeAsync(long caseId, int staffUserId)
    {
        // one SQL statement, so two people who click at the same moment cannot both get the case
        var taken = await db.FraudAlerts.Where(a => a.AlertId == caseId && a.Status == "Pending" && a.AssignedTo == null)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.AssignedTo, staffUserId));
        return taken == 1 ? null : "This case is closed, or somebody already took it.";
    }

    public async Task<string?> ReleaseAsync(long caseId, int staffUserId, bool isManager)
    {
        var released = await db.FraudAlerts
            .Where(a => a.AlertId == caseId && a.Status == "Pending" && a.AssignedTo != null && (isManager || a.AssignedTo == staffUserId))
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.AssignedTo, (int?)null));
        return released == 1 ? null : "This case is closed, or it is not yours to release.";
    }
}
