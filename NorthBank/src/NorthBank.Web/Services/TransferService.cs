using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class TransferService(NorthBankDbContext db) : ITransferService
{
    public Task<List<AccountDto>> GetAccountsAsync(int customerId) =>
        db.Accounts
            .Where(a => a.CustomerId == customerId)   // only this customer's accounts
            .OrderBy(a => a.AccountNumber)
            .Select(a => new AccountDto(a.AccountId, a.AccountNumber, a.AccountType, a.Status,
                a.Balance, a.DailyWireLimit))
            .ToListAsync();

    public Task<List<TransactionDto>> GetHistoryAsync(int customerId, int count = 50) =>
        db.Transactions
            .Where(t => db.Accounts.Any(a => a.AccountId == t.AccountId && a.CustomerId == customerId))   // only their own
            .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.TransactionId)   // newest first
            .Take(count)
            .Select(t => new TransactionDto(t.CreatedAt, t.Description ?? t.TransactionType, t.Direction, t.Amount, t.Status))
            .ToListAsync();

    public async Task<TransferPageDto> GetTransferPageAsync(int customerId, TransferDto? form = null)
    {
        var account = (await GetAccountsAsync(customerId)).SingleOrDefault();
        // a new one-time reference each time the empty form is shown, e.g. TX-3F9A0C71B2D4
        form ??= new TransferDto { Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)) };
        return new TransferPageDto(account, form, await GetHistoryAsync(customerId));
    }

    public async Task<string?> SendAsync(int customerId, TransferDto dto)
    {
        // 1. check the form again: the service never trusts what the browser sent
        if (dto.Amount < 0.01m || decimal.Round(dto.Amount, 2) != dto.Amount)
            return "Enter an amount of at least $0.01 with no more than two decimals.";
        if (!Regex.IsMatch(dto.Reference ?? "", "^TX-[0-9A-F]{12}$"))
            return "This form has expired. Reload the page and try again.";
        var recipient = dto.Recipient?.Trim() ?? "";
        var bank = dto.Bank?.Trim() ?? "";
        if (recipient.Length is 0 or > 100 || bank.Length is 0 or > 100)
            return "Enter the recipient's name and bank.";

        // 2. clean the number: "nb 00000001-01" becomes "NB0000000101"
        var destination = Regex.Replace(dto.Destination ?? "", "[ -]", "").ToUpperInvariant();
        if (!Regex.IsMatch(destination, "^[A-Z0-9]{6,34}$"))
            return "Enter a valid account number or IBAN.";

        // 3. the sender's account (the customer id comes from the cookie) and the receiver, if it is a NorthBank account
        var from = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.CustomerId == customerId);
        if (from is null) return "Not enough money, or your account is not active.";
        var to = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.AccountNumber == destination);
        if (to is null && bank.Replace(" ", "").Equals("NorthBank", StringComparison.OrdinalIgnoreCase))
            return "No NorthBank account has this number.";
        if (to?.AccountId == from.AccountId) return "You cannot send money to your own account.";

        // each is ONE SQL statement that checks and changes the balance at the same time
        Task<int> Take() => db.Accounts
            .Where(a => a.AccountId == from.AccountId && a.Status == "Active" && a.Balance >= dto.Amount)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Balance, a => a.Balance - dto.Amount));
        Task<int> Give() => db.Accounts
            .Where(a => a.AccountId == to!.AccountId && a.Status == "Active")
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Balance, a => a.Balance + dto.Amount));

        // everything below is saved together, or not at all
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            // 4. move the money. Always lock the lower AccountId first, so two people
            //    paying each other at the same moment cannot block each other (deadlock)
            var receiverFirst = to is not null && to.AccountId < from.AccountId;
            if (receiverFirst && await Give() == 0) return "This account cannot receive money.";
            if (await Take() == 0) return "Not enough money, or your account is not active.";
            if (to is not null && !receiverFirst && await Give() == 0) return "This account cannot receive money.";

            // 5. daily limit: our account row is locked now, so two transfers cannot both pass
            var today = DateTime.UtcNow.Date;
            var sentToday = await db.Transactions
                .Where(t => t.AccountId == from.AccountId && t.Direction == "Debit" && t.TransactionType == "Transfer"
                    && t.CreatedAt >= today && t.Status != "Failed" && t.Status != "Cancelled")
                .SumAsync(t => (decimal?)t.Amount) ?? 0;
            if (from.DailyWireLimit is decimal limit && sentToday + dto.Amount > limit)
                return $"This is more than your daily limit of {limit:C}. You can still send {limit - sentToday:C} today.";

            // 6. remember the recipient the first time (piece 2 uses it for the "new recipient" risk signal)
            var beneficiary = await db.Beneficiaries
                .FirstOrDefaultAsync(b => b.CustomerId == customerId && b.AccountOrIban == destination);
            if (beneficiary is null)
            {
                beneficiary = new Beneficiary
                {
                    CustomerId = customerId,
                    FullName = recipient,
                    BankName = bank,
                    AccountOrIban = destination,
                    CreatedAt = DateTime.UtcNow,
                };
                db.Beneficiaries.Add(beneficiary);
                await db.SaveChangesAsync();   // SQL fills BeneficiaryId
            }

            // 7. the sender's row
            var now = DateTime.UtcNow;
            db.Transactions.Add(new Transaction
            {
                TransactionRef = dto.Reference!,
                AccountId = from.AccountId,
                BeneficiaryId = beneficiary.BeneficiaryId,
                CounterAccountId = to?.AccountId,
                Direction = "Debit",
                TransactionType = "Transfer",
                Rail = to is null ? "SWIFT" : "Internal",
                Amount = dto.Amount,
                Description = $"Transfer to {recipient}",
                CounterpartyName = recipient,
                Status = "Completed",   // piece 2 decides the status here (Completed or OnHold)
                CreatedAt = now,
                CompletedAt = now,
            });

            // 8. a NorthBank receiver gets their own row
            if (to is not null)
            {
                var senderName = await db.Users.Where(u => u.UserId == customerId).Select(u => u.FullName).SingleAsync();
                db.Transactions.Add(new Transaction
                {
                    TransactionRef = "TC-" + dto.Reference![3..],
                    AccountId = to.AccountId,
                    CounterAccountId = from.AccountId,
                    Direction = "Credit",
                    TransactionType = "Transfer",
                    Rail = "Internal",
                    Amount = dto.Amount,
                    Description = $"Transfer from {senderName}",
                    CounterpartyName = senderName,
                    Status = "Completed",
                    CreatedAt = now,
                    CompletedAt = now,
                });
            }

            await db.SaveChangesAsync();   // the UNIQUE TransactionRef refuses a second click
            await transaction.CommitAsync();
            return null;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return "This transfer was already sent.";
        }
        catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 1205 })
        {
            return "The bank was busy. Please try again.";   // SQL stopped this transfer to avoid a deadlock
        }
        // returning early without CommitAsync undoes everything above
    }
}
