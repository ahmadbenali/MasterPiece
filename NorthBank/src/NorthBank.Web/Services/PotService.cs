using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

// savings pots (decision 026). Every method changes the ACCOUNT row first and the pot second. The same order everywhere
// means two moves at the same moment wait for each other and cannot block each other (deadlock).
public class PotService(NorthBankDbContext db, ITransferService transfers) : IPotService
{
    public const int MaxPots = 10;
    public const string NotFound = "This pot was not found, or it was deleted.";   // the same words for "not yours"
    public const string AlreadyMoved = "This money was already moved.";
    private const string NoAccountMoney = "Not enough money in your account, or your account is not active.";

    private IQueryable<SavingsPot> OpenPots(int customerId) =>
        db.SavingsPots.Where(p => p.CustomerId == customerId && p.Status == "Open");

    public static string NewReference() => "PT-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6));

    public async Task<PotsPageDto> GetPageAsync(int customerId, PotFormDto? form = null) => new(
        (await transfers.GetAccountsAsync(customerId)).SingleOrDefault(),
        await OpenPots(customerId).OrderBy(p => p.PotId).Select(p => new PotDto(p.PotId, p.Name, p.GoalAmount, p.Balance)).ToListAsync(),
        form ?? new PotFormDto());

    // The account is always locked by its AccountId, like in TransferService. By CustomerId, SQL Server also locks the index row,
    // and two deletes at the same moment then blocked each other. 0 = no account, so the UPDATE finds nothing.
    private Task<int> AccountIdOfAsync(int customerId) =>
        db.Accounts.Where(a => a.CustomerId == customerId).Select(a => a.AccountId).SingleOrDefaultAsync();

    // changes nothing, but locks the account row until the transaction ends
    private Task<int> LockAccountAsync(int accountId) => db.Accounts.Where(a => a.AccountId == accountId)
        .ExecuteUpdateAsync(s => s.SetProperty(a => a.Balance, a => a.Balance));

    public async Task<string?> CreateAsync(int customerId, PotFormDto dto)
    {
        var name = dto.Name?.Trim() ?? "";
        if (name.Length is 0 or > 50) return "Enter a name of up to 50 characters.";
        if (dto.Goal is < 0.01m or > 1_000_000m || decimal.Round(dto.Goal, 2) != dto.Goal)
            return "Enter a goal from $0.01 to $1,000,000 with no more than two decimals.";

        await using var transaction = await db.Database.BeginTransactionAsync();
        await LockAccountAsync(await AccountIdOfAsync(customerId));   // so two tabs cannot both make pot number 10
        if (await OpenPots(customerId).CountAsync() >= MaxPots) return $"You can have up to {MaxPots} pots. Delete one first.";

        db.SavingsPots.Add(new SavingsPot { CustomerId = customerId, Name = name, GoalAmount = dto.Goal, CreatedAt = DateTime.UtcNow });
        try
        {
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return null;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return "You already have a pot with this name.";
        }
    }

    public async Task<string?> MoveAsync(int customerId, PotMoveDto dto)
    {
        // 1. check the form again: the service never trusts what the browser sent
        if (!Regex.IsMatch(dto.Reference ?? "", @"^PT-[0-9A-F]{12}\z")) return "This form has expired. Reload the page and try again.";
        if (dto.Direction is not ("in" or "out")) return "Choose Move in or Move out.";
        if (dto.Amount is < 0.01m or > 1_000_000m || decimal.Round(dto.Amount, 2) != dto.Amount)
            return "Enter an amount from $0.01 to $1,000,000 with no more than two decimals.";

        var intoPot = dto.Direction == "in";
        var potChange = intoPot ? dto.Amount : -dto.Amount;   // the account gets exactly the opposite

        // a second click waits for the first one, then can find the money already gone: say so
        async Task<string?> SecondClick() =>
            await db.Transactions.AnyAsync(t => t.TransactionRef == dto.Reference) ? AlreadyMoved : null;

        // 2. everything below is saved together, or not at all
        var accountId = await AccountIdOfAsync(customerId);
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            // each is ONE SQL statement that checks and changes the balance at the same time
            if (await db.Accounts.Where(a => a.AccountId == accountId && a.Status == "Active" && a.Balance - potChange >= 0)
                    .ExecuteUpdateAsync(s => s.SetProperty(a => a.Balance, a => a.Balance - potChange)) == 0)
                return await SecondClick() ?? (intoPot ? NoAccountMoney : "Your account is not active.");

            var pot = OpenPots(customerId).Where(p => p.PotId == dto.PotId);
            if (await pot.Where(p => p.Balance + potChange >= 0)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.Balance, p => p.Balance + potChange)) == 0)
                return await SecondClick() ?? (await pot.AnyAsync() ? "Not enough money in this pot." : NotFound);

            // 3. the row that explains the move
            AddRow(accountId, dto.PotId, await pot.Select(p => p.Name).SingleAsync(), intoPot, dto.Amount, dto.Reference!);
            await db.SaveChangesAsync();   // the UNIQUE TransactionRef refuses a second click
            await transaction.CommitAsync();
            return null;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return AlreadyMoved;
        }
        catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 1205 })
        {
            return TransferService.Busy;   // SQL stopped this one to avoid a deadlock
        }
        // returning early without CommitAsync undoes everything above
    }

    public async Task<string?> DeleteAsync(int customerId, int potId)
    {
        var accountId = await AccountIdOfAsync(customerId);
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            // every move locks the account first, so from here on the money in the pot cannot change
            await LockAccountAsync(accountId);
            var pot = await OpenPots(customerId).AsNoTracking().SingleOrDefaultAsync(p => p.PotId == potId);
            if (pot is null) return NotFound;

            if (pot.Balance > 0)
            {
                if (await db.Accounts.Where(a => a.AccountId == accountId && a.Status == "Active")
                        .ExecuteUpdateAsync(s => s.SetProperty(a => a.Balance, a => a.Balance + pot.Balance)) == 0)
                    return "Your account is not active, so the money in this pot cannot go back.";
                AddRow(accountId, potId, pot.Name, intoPot: false, pot.Balance, NewReference());
                await db.SaveChangesAsync();
            }
            await OpenPots(customerId).Where(p => p.PotId == potId).ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Balance, 0m).SetProperty(p => p.Status, "Closed").SetProperty(p => p.ClosedAt, DateTime.UtcNow));
            await transaction.CommitAsync();
            return null;
        }
        catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 1205 })
        {
            return TransferService.Busy;
        }
    }

    // seen from the account: into the pot is a Debit, back out is a Credit
    private void AddRow(int accountId, int potId, string name, bool intoPot, decimal amount, string reference)
    {
        var now = DateTime.UtcNow;
        db.Transactions.Add(new Transaction
        {
            TransactionRef = reference,
            AccountId = accountId,
            PotId = potId,
            Direction = intoPot ? "Debit" : "Credit",
            TransactionType = intoPot ? "PotIn" : "PotOut",
            Amount = amount,
            Description = intoPot ? $"Moved to pot: {name}" : $"Moved back from pot: {name}",
            Status = "Completed",
            CreatedAt = now,
            CompletedAt = now,
        });
    }
}
