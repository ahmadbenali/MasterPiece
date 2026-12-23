using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class ConfirmationService(NorthBankDbContext db) : IConfirmationService
{
    private IQueryable<Transaction> Pending(int customerId) =>
        db.Transactions.Where(t => t.Status == "OnHold" && t.Direction == "Debit" && t.TransactionType == "Transfer"
            && db.Accounts.Any(a => a.AccountId == t.AccountId && a.CustomerId == customerId)
            && !db.CustomerConfirmations.Any(c => c.TransactionId == t.TransactionId));

    public Task<List<PendingConfirmationDto>> GetPendingAsync(int customerId) =>
        (from t in Pending(customerId)
         join b in db.Beneficiaries on t.BeneficiaryId equals b.BeneficiaryId into recipients
         from b in recipients.DefaultIfEmpty()
         orderby t.CreatedAt
         select new PendingConfirmationDto(t.TransactionId, t.TransactionRef, t.CreatedAt, t.Amount,
             t.CounterpartyName ?? "", b == null ? "" : b.AccountOrIban ?? "")).ToListAsync();

    public async Task<string?> AnswerAsync(int customerId, long transactionId, bool recognized)
    {
        const string closed = "This transfer was already answered or decided.";
        if (!await Pending(customerId).AnyAsync(t => t.TransactionId == transactionId)) return closed;

        db.CustomerConfirmations.Add(new CustomerConfirmation
        {
            TransactionId = transactionId,
            Response = recognized ? "Recognized" : "NotRecognized",
            RespondedAt = DateTime.UtcNow,
        });
        try
        {
            await db.SaveChangesAsync();
            return null;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return closed;   // a double click: the UNIQUE index kept the first answer
        }
    }

    // every held transfer has one alert, and the alert stays after staff decide
    public Task<List<ConfirmationRowDto>> GetAllAsync(int take) =>
        (from alert in db.FraudAlerts
         join t in db.Transactions on alert.TransactionId equals t.TransactionId
         join a in db.Accounts on t.AccountId equals a.AccountId
         join u in db.Users on a.CustomerId equals u.UserId
         join c in db.CustomerConfirmations on t.TransactionId equals c.TransactionId into answers
         from c in answers.DefaultIfEmpty()
         orderby t.Status == "OnHold" ? 0 : 1, t.CreatedAt descending, t.TransactionId descending
         select new ConfirmationRowDto(t.TransactionId, t.TransactionRef, u.FullName, t.Amount, t.Status,
             c == null ? null : c.Response, c == null ? null : c.RespondedAt)).Take(take).ToListAsync();
}
