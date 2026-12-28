using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

// only reads. Staff change a customer with CustomerAdminService.
public class CustomerOverviewService(NorthBankDbContext db) : ICustomerOverviewService
{
    private const int RulesModelId = 1;   // the seeded "Rules" row in FraudModels
    private const int Rows = 10;          // the length of every list on the page

    public async Task<CustomerOverviewDto?> GetAsync(int customerId)
    {
        var person = await (from u in db.Users
                            join c in db.Customers on u.UserId equals c.CustomerId
                            where u.UserId == customerId && u.Role == "Customer"
                            select new { c.CustomerNumber, u.FullName, u.Email, u.PhoneNumber, c.City, c.NationalId, u.Status, u.CreatedAt })
            .SingleOrDefaultAsync();
        if (person is null) return null;

        var account = await db.Accounts.Where(a => a.CustomerId == customerId)
            .Select(a => new CustomerAccountDto(a.AccountId, a.AccountNumber, a.AccountType, a.Balance, a.DailyWireLimit, a.Status)).SingleOrDefaultAsync();
        var accountId = account?.AccountId ?? 0;   // 0 = no account, so the queries below find nothing
        var card = await db.Cards.Where(c => c.AccountId == accountId)
            .Select(c => new CustomerCardDto(c.Last4, c.Status, c.ExpiresOn)).SingleOrDefaultAsync();
        var own = await db.TransferLimits.AsNoTracking().SingleOrDefaultAsync(l => l.CustomerId == customerId);
        var inPots = await db.SavingsPots.Where(p => p.CustomerId == customerId).SumAsync(p => p.Balance);

        // a move into or out of a savings pot never leaves the customer
        var movements = db.Transactions.Where(t => t.AccountId == accountId && t.PotId == null);
        var sent = movements.Where(t => t.Direction == "Debit" && t.TransactionType == "Transfer");
        var flagged = from t in sent
                      join r in db.FraudAssessments on t.TransactionId equals r.TransactionId
                      where r.ModelId == RulesModelId && (r.RiskLevel == "Medium" || r.RiskLevel == "High")
                      select new { Transfer = t, r.RiskScore, r.RiskLevel };
        var monthAgo = DateTime.UtcNow.AddDays(-30);

        // what staff did to this customer or this account. The customer's own changes have other entity types.
        string userKey = customerId.ToString(), accountKey = accountId.ToString();
        var actions = from l in db.AuditLogs
                      where (l.EntityType == "User" && l.EntityId == userKey) || (l.EntityType == "Account" && l.EntityId == accountKey)
                      join u in db.Users on l.UserId equals u.UserId
                      orderby l.AuditId descending
                      select new CustomerStaffActionDto(l.CreatedAt, u.FullName, l.Action, l.Details);

        return new CustomerOverviewDto(customerId, person.CustomerNumber, person.FullName, person.Email, person.PhoneNumber, person.City,
            person.NationalId is { Length: > 4 } id ? id[^4..] : null, person.Status, person.CreatedAt,
            account, card, own?.DailyLimit, own?.PerTransferLimit, inPots,
            await sent.Where(t => t.Status == "Completed" && t.CreatedAt >= monthAgo).SumAsync(t => t.Amount),
            await flagged.CountAsync(),
            await sent.CountAsync(t => t.Status == "Blocked"),
            await db.LoginSessions.Where(s => s.UserId == customerId).OrderByDescending(s => s.StartedAt).ThenByDescending(s => s.SessionId).Take(Rows)
                .Select(s => new RecentLoginDto(s.StartedAt, s.DeviceName, s.IsSuccessful)).ToListAsync(),
            await flagged.OrderByDescending(x => x.Transfer.CreatedAt).ThenByDescending(x => x.Transfer.TransactionId).Take(Rows)
                .Select(x => new CustomerFlaggedDto(x.Transfer.TransactionId, x.Transfer.CreatedAt, x.Transfer.CounterpartyName ?? "",
                    x.Transfer.Amount, x.RiskScore, x.RiskLevel, x.Transfer.Status)).ToListAsync(),
            await movements.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.TransactionId).Take(Rows)
                .Select(t => new CustomerMovementDto(t.TransactionId, t.CreatedAt, t.TransactionType, t.CounterpartyName,
                    t.Direction == "Credit", t.Amount, t.Status)).ToListAsync(),
            await actions.Take(Rows).ToListAsync());
    }
}
