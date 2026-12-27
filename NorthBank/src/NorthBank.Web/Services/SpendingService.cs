using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class SpendingService(NorthBankDbContext db) : ISpendingService
{
    // only this customer's own transactions
    private IQueryable<Transaction> TransactionsOf(int customerId) =>
        db.Transactions.Where(t => db.Accounts.Any(a => a.AccountId == t.AccountId && a.CustomerId == customerId));

    public async Task<InsightsDto> GetInsightsAsync(int customerId)
    {
        var now = DateTime.UtcNow;
        var thisMonth = new DateTime(now.Year, now.Month, 1);
        var firstMonth = thisMonth.AddMonths(-5);

        // only finished money counts: a held transfer may still come back, and a rejected one did.
        // A move into or out of a savings pot is neither spending nor income.
        var done = TransactionsOf(customerId).Where(t => t.Status == "Completed" && t.PotId == null);
        var spent = done.Where(t => t.Direction == "Debit");

        // a refund is the customer's own money coming back, and the opening deposit was there before: neither is income
        var moneyIn = await done.Where(t => t.Direction == "Credit" && t.CreatedAt >= thisMonth
                && t.TransactionType != "Refund" && !t.TransactionRef.StartsWith("OPEN-"))
            .SumAsync(t => (decimal?)t.Amount) ?? 0;

        var byMonth = await spent.Where(t => t.CreatedAt >= firstMonth)
            .GroupBy(t => new { t.CreatedAt.Year, t.CreatedAt.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Amount = g.Sum(t => t.Amount) }).ToListAsync();
        var months = Enumerable.Range(0, 6).Select(i => firstMonth.AddMonths(i))
            .Select(m => new MonthSpendingDto(m, byMonth.SingleOrDefault(x => x.Year == m.Year && x.Month == m.Month)?.Amount ?? 0))
            .ToList();

        var categories = (await spent.Where(t => t.CreatedAt >= thisMonth)
                .GroupBy(t => t.CategoryId).Select(g => new { Id = g.Key, Amount = g.Sum(t => t.Amount) }).ToListAsync())
            .OrderByDescending(x => x.Amount).ToList();
        var names = await db.SpendingCategories.ToDictionaryAsync(c => c.CategoryId, c => c.Name);

        return new InsightsDto(moneyIn, months[^1].Amount, months,
            categories.Select(x => new CategorySpendingDto(x.Id is int id ? names[id] : null, x.Amount)).ToList());
    }

    public async Task<string?> SetCategoryAsync(int customerId, long transactionId, int? categoryId)
    {
        if (categoryId is int id && !await db.SpendingCategories.AnyAsync(c => c.CategoryId == id))
            return "Choose a category from the list.";

        // money out only, only the customer's own, and not a move into a savings pot
        var changed = await TransactionsOf(customerId).Where(t => t.TransactionId == transactionId && t.Direction == "Debit" && t.PotId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.CategoryId, categoryId));
        return changed == 0 ? "This payment was not found." : null;
    }
}
