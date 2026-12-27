using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class TransferService(NorthBankDbContext db) : ITransferService
{
    public const string Busy = "The bank was busy. Please try again.";   // nothing moved; trying again is safe
    private const int RulesModelId = 1;   // the seeded "Rules" row in FraudModels

    private static SendResult Refuse(string why) => new(SendOutcome.Refused, why);

    // every transfer this account tried to send, except the ones that never happened (Failed, Cancelled)
    private IQueryable<Transaction> AttemptsOf(int accountId) =>
        db.Transactions.Where(t => t.AccountId == accountId && t.Direction == "Debit"
            && t.TransactionType == "Transfer" && t.Status != "Failed" && t.Status != "Cancelled");

    // the attempts whose money is really gone (sent or on hold). A rejected one (Blocked) was refunded,
    // so it does not use up the day's limit.
    private IQueryable<Transaction> DebitsOf(int accountId) => AttemptsOf(accountId).Where(t => t.Status != "Blocked");

    public Task<List<AccountDto>> GetAccountsAsync(int customerId) =>
        db.Accounts
            .Where(a => a.CustomerId == customerId)   // only this customer's accounts
            .OrderBy(a => a.AccountNumber)
            .Select(a => new AccountDto(a.AccountId, a.AccountNumber, a.AccountType, a.Status,
                a.Balance,
                db.TransferLimits.Where(l => l.CustomerId == customerId).Select(l => (decimal?)l.DailyLimit).FirstOrDefault() ?? a.DailyWireLimit,
                db.TransferLimits.Where(l => l.CustomerId == customerId).Select(l => (decimal?)l.PerTransferLimit).FirstOrDefault(),
                db.SavingsPots.Where(p => p.CustomerId == customerId).Sum(p => (decimal?)p.Balance) ?? 0))
            .ToListAsync();

    // the lower one of the bank's limit and the customer's own
    private static decimal? DailyLimitOf(Account account, TransferLimit? own) =>
        own is not null && !(account.DailyWireLimit < own.DailyLimit) ? own.DailyLimit : account.DailyWireLimit;

    private async Task<decimal> SentTodayAsync(int accountId)
    {
        var today = DateTime.UtcNow.Date;
        return await DebitsOf(accountId).Where(t => t.CreatedAt >= today).SumAsync(t => (decimal?)t.Amount) ?? 0;
    }

    public async Task<TransferLimitsDto?> GetLimitsAsync(int customerId)
    {
        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.CustomerId == customerId);
        if (account is null) return null;
        var own = await db.TransferLimits.AsNoTracking().SingleOrDefaultAsync(l => l.CustomerId == customerId);
        return new TransferLimitsDto(DailyLimitOf(account, own), own?.PerTransferLimit, await SentTodayAsync(account.AccountId));
    }

    private const int HistoryPageSize = 25;

    private Task<List<SpendingCategory>> CategoriesAsync() => db.SpendingCategories.AsNoTracking()
        .OrderBy(c => c.Name == "Other").ThenBy(c => c.CategoryId).ToListAsync();   // "Other" is always last

    // only this customer's own transactions
    private IQueryable<Transaction> TransactionsOf(int customerId) =>
        db.Transactions.Where(t => db.Accounts.Any(a => a.AccountId == t.AccountId && a.CustomerId == customerId));

    private static IQueryable<TransactionDto> NewestFirst(IQueryable<Transaction> rows, int skip, int take) =>
        rows.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.TransactionId)
            .Skip(skip).Take(take)
            .Select(t => new TransactionDto(t.TransactionId, t.CreatedAt, t.Description ?? t.TransactionType, t.Direction, t.Amount, t.Status, t.CategoryId, t.PotId != null));

    public Task<List<TransactionDto>> GetHistoryAsync(int customerId, int count = 50) =>
        NewestFirst(TransactionsOf(customerId), 0, count).ToListAsync();

    public Task<List<TransactionDto>> GetHeldAsync(int customerId) =>
        NewestFirst(TransactionsOf(customerId).Where(t => t.Status == "OnHold"), 0, 50).ToListAsync();

    public async Task<HistoryPageDto> GetHistoryPageAsync(int customerId, HistoryFilterDto filter)
    {
        var rows = TransactionsOf(customerId);
        // a move into or out of a savings pot stays the customer's own money, so only "All" shows it
        if (filter.Direction == "in") rows = rows.Where(t => t.Direction == "Credit" && t.PotId == null);
        if (filter.Direction == "out") rows = rows.Where(t => t.Direction == "Debit" && t.PotId == null);
        var search = filter.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
            rows = rows.Where(t => (t.Description ?? t.TransactionType).Contains(search) || t.TransactionRef.Contains(search));

        var total = await rows.CountAsync();
        var pageCount = Math.Max(1, (total + HistoryPageSize - 1) / HistoryPageSize);
        var page = Math.Clamp(filter.PageNumber, 1, pageCount);   // a wrong number in the address shows the nearest page
        return new HistoryPageDto((await GetAccountsAsync(customerId)).SingleOrDefault(),
            await NewestFirst(rows, (page - 1) * HistoryPageSize, HistoryPageSize).ToListAsync(), total, page, pageCount, filter,
            await CategoriesAsync());
    }

    public async Task<TransferPageDto> GetTransferPageAsync(int customerId, TransferDto? form = null)
    {
        var account = (await GetAccountsAsync(customerId)).SingleOrDefault();
        // a new one-time reference each time the empty form is shown, e.g. TX-3F9A0C71B2D4
        form ??= new TransferDto { Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)) };
        var lastUsed = await db.Beneficiaries.Where(b => b.CustomerId == customerId)
            .Select(b => new
            {
                b.AccountOrIban,
                CategoryId = db.Transactions.Where(t => t.BeneficiaryId == b.BeneficiaryId && t.CategoryId != null)
                    .OrderByDescending(t => t.TransactionId).Select(t => t.CategoryId).FirstOrDefault(),
            })
            .Where(x => x.CategoryId != null).ToListAsync();
        return new TransferPageDto(account, form, await GetHistoryAsync(customerId), await CategoriesAsync(),
            lastUsed.DistinctBy(x => x.AccountOrIban).ToDictionary(x => x.AccountOrIban, x => x.CategoryId!.Value),
            await GetRecipientsAsync(customerId));
    }

    private async Task<List<RecipientDto>> GetRecipientsAsync(int customerId)
    {
        // a subscription payment also saves its company here, but nobody sends money to it by hand
        var rows = await db.Beneficiaries
            .Where(b => b.CustomerId == customerId && !db.Accounts.Any(a => a.AccountNumber == b.AccountOrIban
                && db.SubscriptionPlans.Any(p => p.AccountId == a.AccountId)))
            .OrderByDescending(b => b.BeneficiaryId)
            .Select(b => new RecipientDto(b.FullName, b.BankName ?? "", b.AccountOrIban, b.IsFavorite)).ToListAsync();
        return rows.DistinctBy(r => r.Destination).ToList();
    }

    // This never adds a recipient: the risk score treats a saved one as known, so a stranger must not get in this way.
    public Task SetFavoriteAsync(int customerId, string? destination, bool favorite) =>
        db.Beneficiaries.Where(b => b.CustomerId == customerId && b.AccountOrIban == destination)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.IsFavorite, favorite));

    public async Task<SendResult> SendAsync(int customerId, TransferDto dto, int? moneyRequestId = null)
    {
        // 1. check the form again: the service never trusts what the browser sent
        if (dto.Amount < 0.01m || decimal.Round(dto.Amount, 2) != dto.Amount)
            return Refuse("Enter an amount of at least $0.01 with no more than two decimals.");
        if (!Regex.IsMatch(dto.Reference ?? "", "^TX-[0-9A-F]{12}$"))
            return Refuse("This form has expired. Reload the page and try again.");
        var recipient = dto.Recipient?.Trim() ?? "";
        var bank = dto.Bank?.Trim() ?? "";
        if (recipient.Length is 0 or > 100 || bank.Length is 0 or > 100)
            return Refuse("Enter the recipient's name and bank.");

        if (dto.CategoryId is int category && !await db.SpendingCategories.AnyAsync(c => c.CategoryId == category))
            return Refuse("Choose a category from the list.");

        // 2. clean the number: "nb 00000001-01" becomes "NB0000000101"
        var destination = Regex.Replace(dto.Destination ?? "", "[ -]", "").ToUpperInvariant();
        if (!Regex.IsMatch(destination, "^[A-Z0-9]{6,34}$"))
            return Refuse("Enter a valid account number or IBAN.");

        // 3. the sender's account (the customer id comes from the cookie) and the receiver, if it is a NorthBank account
        var from = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.CustomerId == customerId);
        if (from is null) return Refuse("Not enough money, or your account is not active.");
        var to = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.AccountNumber == destination);
        if (to is null && bank.Replace(" ", "").Equals("NorthBank", StringComparison.OrdinalIgnoreCase))
            return Refuse("No NorthBank account has this number.");
        if (to?.AccountId == from.AccountId) return Refuse("You cannot send money to your own account.");

        // the customer's own limits (Security page); the fraud rules below keep using the bank's limit
        var own = await db.TransferLimits.AsNoTracking().SingleOrDefaultAsync(l => l.CustomerId == customerId);
        if (own is not null && dto.Amount > own.PerTransferLimit)
            return Refuse($"This is more than your limit of {own.PerTransferLimit:C} for one transfer. You can change it on the Security page.");
        var dailyLimit = DailyLimitOf(from, own);

        // 3b. the risk score, from reads only, BEFORE any money moves.
        //     The limits come from the Fraud rules page, read again for every transfer.
        //     High = hold: the sender is debited, the receiver is paid only after a person approves.
        var facts = await CollectFactsAsync(customerId, from, destination, dto.Amount);
        var risk = RiskScorer.Score(facts, await db.FraudRules.AsNoTracking().SingleAsync());
        var hold = risk.Level == "High";
        if (hold && to is not null && to.Status != "Active") return Refuse("This account cannot receive money.");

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
            // a payment for a money request: claim the request first. Only one click can change it from Pending,
            // and a refused payment undoes the claim, so the request waits again.
            if (moneyRequestId is int requestId && await db.MoneyRequests
                    .Where(r => r.MoneyRequestId == requestId && r.PayerId == customerId && r.Status == "Pending")
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, "Accepted")
                        .SetProperty(r => r.TransactionRef, dto.Reference).SetProperty(r => r.AnsweredAt, DateTime.UtcNow)) == 0)
                return Refuse(MoneyRequestService.Closed);

            // 4. move the money. Always lock the lower AccountId first, so two people
            //    paying each other at the same moment cannot block each other (deadlock).
            //    A held transfer only takes from the sender, so there is one row and no order to keep.
            var receiverFirst = !hold && to is not null && to.AccountId < from.AccountId;
            if (receiverFirst && await Give() == 0) return Refuse("This account cannot receive money.");
            if (await Take() == 0) return Refuse("Not enough money, or your account is not active.");
            if (!hold && to is not null && !receiverFirst && await Give() == 0) return Refuse("This account cannot receive money.");

            // 5. daily limit: our account row is locked now, so two transfers cannot both pass
            var sentToday = await SentTodayAsync(from.AccountId);
            if (dailyLimit is decimal limit && sentToday + dto.Amount > limit)
                return Refuse($"This is more than your daily limit of {limit:C}. You can still send {Math.Max(0, limit - sentToday):C} today.");

            // 6. remember the recipient the first time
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

            // 7. the sender's row. A held transfer is OnHold and not finished yet.
            var now = DateTime.UtcNow;
            var senderRow = new Transaction
            {
                TransactionRef = dto.Reference!,
                AccountId = from.AccountId,
                BeneficiaryId = beneficiary.BeneficiaryId,
                CategoryId = dto.CategoryId,
                CounterAccountId = to?.AccountId,
                Direction = "Debit",
                TransactionType = "Transfer",
                Rail = to is null ? "SWIFT" : "Internal",
                Amount = dto.Amount,
                Description = $"Transfer to {recipient}",
                CounterpartyName = recipient,
                Status = hold ? "OnHold" : "Completed",
                CreatedAt = now,
                CompletedAt = hold ? null : now,
            };
            db.Transactions.Add(senderRow);

            // 8. a NorthBank receiver gets their own row, but only when the money really reaches them
            if (to is not null && !hold)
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
                db.Notifications.Add(Notification.For(to.CustomerId, $"You received {dto.Amount:C} from {senderName}."));
            }
            if (hold)
                db.Notifications.Add(Notification.For(customerId,
                    $"Your transfer of {dto.Amount:C} to {recipient} is on hold. Was this you?", "/customer/fraudconfirmation"));

            await db.SaveChangesAsync();   // the UNIQUE TransactionRef refuses a second click; SQL fills TransactionId

            // 9. every transfer keeps its score and its reasons; a High one also raises an alert
            db.FraudAssessments.Add(new FraudAssessment
            {
                TransactionId = senderRow.TransactionId,
                ModelId = RulesModelId,
                RiskScore = risk.Score,
                RiskLevel = risk.Level,
                AssessedAt = now,
                Features = JsonSerializer.Serialize(facts),   // numbers only: the LLMs read these later
                Factors = risk.Factors.Select(f => new AssessmentFactor { FactorName = f.Name, Weight = f.Weight }).ToList(),
            });
            if (hold)
                db.FraudAlerts.Add(new FraudAlert
                {
                    TransactionId = senderRow.TransactionId,
                    CombinedRiskScore = risk.Score,
                    RiskLevel = risk.Level,
                    Indicators = string.Join(" · ", risk.Factors.Select(f => f.Name)),
                    FlaggedAt = now,
                });
            await db.SaveChangesAsync();

            await transaction.CommitAsync();
            return new SendResult(hold ? SendOutcome.Held : SendOutcome.Sent);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Refuse("This transfer was already sent.");
        }
        catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 1205 })
        {
            return Refuse(Busy);   // SQL stopped this transfer to avoid a deadlock
        }
        // returning early without CommitAsync undoes everything above
    }

    // the facts the scorer needs. Only reads, no locks, so two transfers at the same moment can both score a little low;
    // that is fine for a score. The daily limit itself is still checked under the lock.
    private async Task<RiskFacts> CollectFactsAsync(int customerId, Account from, string destination, decimal amount)
    {
        var now = DateTime.UtcNow;
        var done = DebitsOf(from.AccountId).Where(t => t.Status == "Completed");
        var priorCount = await done.CountAsync();
        var average = priorCount == 0 ? null : await done.AverageAsync(t => (decimal?)t.Amount);

        var tenMinutesAgo = now.AddMinutes(-10);
        // rejected tries count here: someone who keeps trying after a rejection is moving fast
        var recent = await AttemptsOf(from.AccountId).CountAsync(t => t.CreatedAt >= tenMinutesAgo) + 1;   // + this one
        var today = now.Date;
        var dailyTotal = (await DebitsOf(from.AccountId).Where(t => t.CreatedAt >= today)
            .SumAsync(t => (decimal?)t.Amount) ?? 0) + amount;

        var dayAgo = now.AddHours(-24);
        var failedLogins = await db.LoginSessions.CountAsync(s => s.UserId == customerId && !s.IsSuccessful && s.StartedAt >= dayAgo);

        // a recipient is "new" until a transfer to it went through: one that was rejected does not make it trusted
        var beneficiaryId = await db.Beneficiaries.Where(b => b.CustomerId == customerId && b.AccountOrIban == destination)
            .Select(b => (int?)b.BeneficiaryId).FirstOrDefaultAsync();
        var newRecipient = beneficiaryId is null
            || await db.Transactions.AnyAsync(t => t.BeneficiaryId == beneficiaryId && t.Status == "Blocked");
        var others = !newRecipient ? 0 : await db.Beneficiaries
            .Where(b => b.AccountOrIban == destination && b.CustomerId != customerId && b.CreatedAt >= dayAgo)
            .Select(b => b.CustomerId).Distinct().CountAsync();

        return new RiskFacts(amount, average, priorCount, newRecipient, recent, dailyTotal,
            from.DailyWireLimit, failedLogins, others);
    }
}
