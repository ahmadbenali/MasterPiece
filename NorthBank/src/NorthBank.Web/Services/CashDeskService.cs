using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

// cash in and out, by staff only (decision 004)
public class CashDeskService(NorthBankDbContext db) : ICashDeskService
{
    private const int ReferenceLength = 15;   // "CD-" and 12 characters
    private const string AlreadyRecorded = "This cash was already recorded.";

    public async Task<CashDeskPageDto> GetAsync(CashFormDto? form = null)
    {
        // an empty form gets a new reference; so does a form whose cash was already recorded
        if (form is null || await db.Transactions.AnyAsync(t => t.TransactionRef == form.Reference))
            form = new CashFormDto { Reference = "CD-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)) };

        // the log row starts with the reference, so it leads to its transaction
        var latest = await (from l in db.AuditLogs
                            where l.Action == "CashDeposit" || l.Action == "CashWithdrawal"
                            join staff in db.Users on l.UserId equals staff.UserId
                            join t in db.Transactions on l.Details!.Substring(0, ReferenceLength) equals t.TransactionRef
                            join a in db.Accounts on t.AccountId equals a.AccountId
                            join owner in db.Users on a.CustomerId equals owner.UserId
                            orderby l.AuditId descending
                            select new CashRowDto(l.CreatedAt, staff.FullName, a.AccountNumber, owner.FullName,
                                t.TransactionType, t.Amount, l.Details!.Substring(ReferenceLength + 1)))
            .Take(20).ToListAsync();
        return new CashDeskPageDto(form, latest);
    }

    public async Task<string?> RecordAsync(CashFormDto dto, int staffUserId)
    {
        // 1. check the form again: the service never trusts what the browser sent
        if (!Regex.IsMatch(dto.Reference ?? "", "^CD-[0-9A-F]{12}$"))
            return "This form has expired. Reload the page and try again.";
        if (dto.Type is not ("Deposit" or "Withdrawal")) return "Choose deposit or withdrawal.";
        if (dto.Amount < 0.01m || decimal.Round(dto.Amount, 2) != dto.Amount)
            return "Enter an amount of at least $0.01 with no more than two decimals.";
        if (dto.Amount >= 1_000_000_000m) return "This amount is too large.";   // the database column has a maximum
        var reason = dto.Reason?.Trim() ?? "";
        if (reason.Length is 0 or > 200) return "Enter a reason of up to 200 characters.";

        // 2. clean the number, the same way as a transfer: "nb 00000001-01" becomes "NB0000000101"
        var number = Regex.Replace(dto.AccountNumber ?? "", "[ -]", "").ToUpperInvariant();
        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.AccountNumber == number);
        if (account is null) return "No NorthBank account has this number.";

        var deposit = dto.Type == "Deposit";
        var change = deposit ? dto.Amount : -dto.Amount;
        var now = DateTime.UtcNow;

        // 3. everything below is saved together, or not at all
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            // ONE SQL statement checks and changes the balance, so two people cannot take the same money
            var changed = await db.Accounts
                .Where(a => a.AccountId == account.AccountId && a.Status == "Active" && a.Balance + change >= 0
                    && db.Users.Any(u => u.UserId == a.CustomerId && u.Status == "Active"))
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.Balance, a => a.Balance + change));
            if (changed == 0)
            {
                // a second click waits for the first one, then finds the money already gone: say so
                if (await db.Transactions.AnyAsync(t => t.TransactionRef == dto.Reference)) return AlreadyRecorded;
                return deposit ? "The account or its owner is not active."
                    : "Not enough money, or the account or its owner is not active.";
            }

            db.Transactions.Add(new Transaction
            {
                TransactionRef = dto.Reference!,
                AccountId = account.AccountId,
                Direction = deposit ? "Credit" : "Debit",
                TransactionType = dto.Type,
                Amount = dto.Amount,
                Description = deposit ? "Cash deposit" : "Cash withdrawal",   // the customer sees this, never the reason
                Status = "Completed",
                CreatedAt = now,
                CompletedAt = now,
            });
            // the log points to the account: Reports opens every "Transaction" as a transfer case, and cash has none
            db.AuditLogs.Add(new AuditLog
            {
                UserId = staffUserId,
                Action = "Cash" + dto.Type,
                EntityType = "Account",
                EntityId = account.AccountId.ToString(),
                Details = $"{dto.Reference} {reason}",
                CreatedAt = now,
            });
            db.Notifications.Add(Notification.For(account.CustomerId, deposit
                ? $"Cash deposit of {dto.Amount:C} to your account."
                : $"Cash withdrawal of {dto.Amount:C} from your account."));
            await db.SaveChangesAsync();   // the UNIQUE TransactionRef refuses a second click
            await transaction.CommitAsync();
            return null;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return AlreadyRecorded;
        }
        catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 1205 })
        {
            return TransferService.Busy;   // SQL stopped this one to avoid a deadlock
        }
        // returning early without CommitAsync undoes everything above
    }
}
