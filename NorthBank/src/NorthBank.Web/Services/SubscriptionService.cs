using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class SubscriptionService(NorthBankDbContext db, ITransferService transfers) : ISubscriptionService
{
    private const int SubscriptionsCategoryId = 6;   // the seeded "Subscriptions" row in SpendingCategories
    private const string NotFound = "This subscription was not found, or it already changed.";

    private IQueryable<Subscription> Of(int customerId) =>
        db.Subscriptions.Where(s => s.CustomerId == customerId && s.Status != "Cancelled");

    // a suspended customer cannot log in to stop a payment, so nothing is paid for them either
    private IQueryable<Subscription> Due(DateOnly today) => db.Subscriptions.Where(s => s.Status == "Active"
        && s.NextPaymentDate <= today && db.Users.Any(u => u.UserId == s.CustomerId && u.Status == "Active"));

    public async Task<SubscriptionsPageDto> GetAsync(int customerId, DateOnly today)
    {
        var mine = await (from s in Of(customerId)
                          join p in db.SubscriptionPlans on s.PlanId equals p.PlanId
                          orderby s.NextPaymentDate, p.Name
                          select new SubscriptionRowDto(s.SubscriptionId, p.Name, s.Amount, s.NextPaymentDate, s.Status, s.LastResult)).ToListAsync();
        var taken = Of(customerId).Select(s => s.PlanId);
        var available = await db.SubscriptionPlans.Where(p => !p.IsStopped && !taken.Contains(p.PlanId)).OrderBy(p => p.Name)
            .Select(p => new PlanDto(p.PlanId, p.Name, p.Amount)).ToListAsync();
        return new SubscriptionsPageDto(today, mine, available);
    }

    public async Task<string?> SubscribeAsync(int customerId, int planId, DateOnly firstPayment, DateOnly today)
    {
        if (firstPayment < today || firstPayment > today.AddYears(1)) return "Choose a first payment date from today to one year from now.";
        var plan = await db.SubscriptionPlans.AsNoTracking().SingleOrDefaultAsync(p => p.PlanId == planId);
        if (plan is null) return "This service was not found.";
        if (plan.IsStopped) return "This service takes no new subscribers.";
        if (await db.Accounts.AnyAsync(a => a.AccountNumber == plan.AccountNumber && a.CustomerId == customerId)) return "You cannot subscribe to your own service.";

        db.Subscriptions.Add(new Subscription
        {
            CustomerId = customerId, PlanId = planId, Amount = plan.Amount,   // the price comes from the database, never from the form
            StartDate = firstPayment, NextPaymentDate = firstPayment,
            PaymentKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)), CreatedAt = DateTime.UtcNow,
        });
        try
        {
            await db.SaveChangesAsync();
            return null;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return "You already have this subscription.";
        }
    }

    public async Task<string?> SetActiveAsync(int customerId, int subscriptionId, bool active, DateOnly today)
    {
        var from = active ? "Paused" : "Active";
        var row = await Of(customerId).AsNoTracking().SingleOrDefaultAsync(s => s.SubscriptionId == subscriptionId && s.Status == from);
        if (row is null) return NotFound;

        // dates that passed while it was paused are skipped, not charged
        var next = active && row.NextPaymentDate < today ? Subscription.NextDate(row.StartDate, today) : row.NextPaymentDate;
        var changed = await Of(customerId)
            .Where(s => s.SubscriptionId == subscriptionId && s.Status == from && s.NextPaymentDate == row.NextPaymentDate)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.Status, active ? "Active" : "Paused").SetProperty(s => s.NextPaymentDate, next));
        return changed == 0 ? NotFound : null;
    }

    public async Task<string?> CancelAsync(int customerId, int subscriptionId) =>
        await Of(customerId).Where(s => s.SubscriptionId == subscriptionId)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.Status, "Cancelled")) == 0 ? NotFound : null;

    public Task<List<int>> GetDueAsync(DateOnly today) =>
        Due(today).OrderBy(s => s.SubscriptionId).Select(s => s.SubscriptionId).ToListAsync();

    public async Task PayAsync(int subscriptionId, DateOnly today)
    {
        var due = await (from s in Due(today).Where(s => s.SubscriptionId == subscriptionId)
                         join p in db.SubscriptionPlans on s.PlanId equals p.PlanId
                         select new { s.CustomerId, s.Amount, s.StartDate, s.NextPaymentDate, s.PaymentKey, p.Name, p.AccountNumber,
                             IsNorthBank = db.Accounts.Any(a => a.AccountNumber == p.AccountNumber) }).SingleOrDefaultAsync();
        if (due is null) return;   // paused or cancelled since the list was made

        // the same subscription and date always give the same reference, and the database accepts a reference once.
        // So a crash after the money moved, or a second copy of the app, cannot pay twice.
        var reference = $"TX-{due.PaymentKey}{due.NextPaymentDate.DayNumber - new DateOnly(2020, 1, 1).DayNumber:X4}";
        // The transfer form also sends a reference, so only this exact payment counts as paid, not just any row with the reference.
        Task<string?> StatusOfPayment() => db.Transactions
            .Where(t => t.TransactionRef == reference && t.Direction == "Debit" && t.Amount == due.Amount
                && db.Beneficiaries.Any(b => b.BeneficiaryId == t.BeneficiaryId && b.AccountOrIban == due.AccountNumber)
                && db.Accounts.Any(a => a.AccountId == t.AccountId && a.CustomerId == due.CustomerId))
            .Select(t => t.Status).SingleOrDefaultAsync();

        string? error = null;
        if (await StatusOfPayment() is null)
            error = (await transfers.SendAsync(due.CustomerId, new TransferDto
            {
                Reference = reference, Recipient = due.Name, Bank = due.IsNorthBank ? "NorthBank" : "Other bank", Destination = due.AccountNumber,
                Amount = due.Amount, CategoryId = SubscriptionsCategoryId,
            })).Error;
        if (error == TransferService.Busy) return;   // still due, so the next round tries again

        var day = due.NextPaymentDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
        var status = await StatusOfPayment();
        var result = status switch
        {
            null => $"{day}: payment failed. {error}",
            "OnHold" => $"{day}: payment under review",
            _ => $"{day}: paid",
        };
        // one payment, even if the app was off for months. Only these two columns, so a pause made meanwhile stays.
        var next = Subscription.NextDate(due.StartDate, today.AddDays(1));
        await using var transaction = await db.Database.BeginTransactionAsync();
        var changed = await db.Subscriptions.Where(s => s.SubscriptionId == subscriptionId && s.NextPaymentDate == due.NextPaymentDate)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.NextPaymentDate, next).SetProperty(s => s.LastResult, result));

        // a held payment already has its own message from SendAsync, and a paid one needs none
        if (changed == 1 && status is null)
        {
            db.ChangeTracker.Clear();   // a refused transfer can leave unsaved rows here; saving them would record money that never moved
            db.Notifications.Add(Notification.For(due.CustomerId, $"Your {due.Name} payment of {due.Amount:C} failed. {error}", "/customer/subscriptions"));
            await db.SaveChangesAsync();
        }
        await transaction.CommitAsync();
    }
}
