using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class CompanyService(NorthBankDbContext db) : ICompanyService
{
    public Task<List<CompanyRowDto>> GetAsync() =>
        (from p in db.SubscriptionPlans
         join a in db.Accounts on p.AccountNumber equals a.AccountNumber into accounts
         from a in accounts.DefaultIfEmpty()   // null = an account at another bank
         join u in db.Users on a.CustomerId equals u.UserId into owners
         from u in owners.DefaultIfEmpty()
         orderby p.Name
         select new CompanyRowDto(p.PlanId, p.Name, p.Amount, u.FullName, p.AccountNumber, a.AccountType,
             db.Subscriptions.Count(s => s.PlanId == p.PlanId && s.Status != "Cancelled"), p.IsStopped)).ToListAsync();

    public async Task<string?> SaveAsync(CompanyFormDto dto, int managerId)
    {
        var name = dto.Name.Trim();
        if (decimal.Round(dto.Price, 2) != dto.Price) return "Use no more than two decimals in the price.";

        SubscriptionPlan? plan;
        string action, details;
        await using var transaction = await db.Database.BeginTransactionAsync();   // the company and the log row, together
        if (dto.PlanId == 0)
        {
            var number = Regex.Replace(dto.AccountNumber ?? "", "[ -]", "").ToUpperInvariant();   // the same rule as a transfer
            if (!Regex.IsMatch(number, "^[A-Z0-9]{6,34}$")) return "Enter a valid account number or IBAN.";
            var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.AccountNumber == number);
            // a typing mistake, or a number that a future customer would get
            if (account is null && Regex.IsMatch(number, "^NB[0-9]{10}$")) return "No NorthBank account has this number.";
            if (account is not null && account.Status != "Active") return "This NorthBank account is not active.";
            db.SubscriptionPlans.Add(plan = new SubscriptionPlan { Name = name, Amount = dto.Price, AccountNumber = number });
            (action, details) = ("AddCompany", $"{name}, {dto.Price:C} a month, account {number}");
        }
        else
        {
            // the account never changes: the payments of current subscribers would silently go to somebody else
            plan = await db.SubscriptionPlans.SingleOrDefaultAsync(p => p.PlanId == dto.PlanId);
            if (plan is null) return "This company was not found.";
            if (plan.Name == name && plan.Amount == dto.Price) return "Nothing changed: this is already the name and the price.";
            (action, details) = ("EditCompany", $"{plan.Name}, {plan.Amount:C} → {name}, {dto.Price:C}");
            plan.Name = name;
            plan.Amount = dto.Price;   // a subscription has its own copy, so current subscribers keep the price they agreed to
            // only an account the bank opened for a company gets the new name; the name of a real person must stay
            await db.Users.Where(u => db.Accounts.Any(a => a.AccountNumber == plan.AccountNumber && a.CustomerId == u.UserId && a.AccountType == "Company"))
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.FullName, name).SetProperty(u => u.UpdatedAt, DateTime.UtcNow));
        }

        try
        {
            await db.SaveChangesAsync();   // SQL fills plan.PlanId
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return "Another company already has this name.";
        }
        await LogAsync(action, plan.PlanId, managerId, details);
        await transaction.CommitAsync();
        return null;
    }

    public async Task<string?> SetStoppedAsync(int planId, bool stopped, int managerId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var changed = await db.SubscriptionPlans.Where(p => p.PlanId == planId && p.IsStopped != stopped)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsStopped, stopped));
        if (changed == 0) return "Nothing changed: somebody already changed this company, or it was not found.";

        var name = await db.SubscriptionPlans.Where(p => p.PlanId == planId).Select(p => p.Name).SingleAsync();
        await LogAsync(stopped ? "StopCompany" : "OfferCompany", planId, managerId, name);
        await transaction.CommitAsync();
        return null;
    }

    private Task LogAsync(string action, int planId, int managerId, string details)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = managerId, Action = action, EntityType = "Company", EntityId = planId.ToString(), Details = details, CreatedAt = DateTime.UtcNow,
        });
        return db.SaveChangesAsync();
    }
}
