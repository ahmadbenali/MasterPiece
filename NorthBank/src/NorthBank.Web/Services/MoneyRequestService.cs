using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class MoneyRequestService(NorthBankDbContext db, ITransferService transfers, IPinService pins) : IMoneyRequestService
{
    public const string Closed = "This request was not found, or it was already answered.";   // the same words for "not yours"
    private const string Page = "/customer/requests";
    private const int FriendsCategoryId = 8;   // the seeded "Friends & family" row in SpendingCategories

    private IQueryable<MoneyRequest> Waiting(int requestId) =>
        db.MoneyRequests.Where(r => r.MoneyRequestId == requestId && r.Status == "Pending");

    public async Task<MoneyRequestsPageDto> GetPageAsync(int customerId, MoneyRequestFormDto? form = null)
    {
        // waiting ones first, then the newest; "payment" is what really happened to the money
        var rows = await (from r in db.MoneyRequests
                          where r.PayerId == customerId || r.RequesterId == customerId
                          join t in db.Transactions on r.TransactionRef equals t.TransactionRef into payments
                          from t in payments.DefaultIfEmpty()
                          join a in db.Accounts on (r.PayerId == customerId ? r.RequesterId : r.PayerId) equals a.CustomerId
                          join u in db.Users on r.RequesterId equals u.UserId
                          orderby r.Status == "Pending" ? 0 : 1, r.MoneyRequestId descending
                          select new { r, Payment = t == null ? null : t.Status, a.AccountNumber, Requester = u.FullName })
            .AsNoTracking().Take(100).ToListAsync();

        List<MoneyRequestRowDto> Rows(bool askedOfMe) => rows.Where(x => (x.r.PayerId == customerId) == askedOfMe)
            .Select(x => new MoneyRequestRowDto(x.r.MoneyRequestId,
                askedOfMe ? x.Requester : "",   // the person who asks never learns a name from an account number
                x.AccountNumber, x.r.Amount, x.r.CreatedAt, StatusFor(askedOfMe, x.r.Status, x.Payment), x.r.Status == "Pending")).ToList();
        return new MoneyRequestsPageDto(Rows(true), Rows(false), form ?? new MoneyRequestFormDto());
    }

    // the receiver must not know that a payment is on hold (decision 016), so for them it still waits
    private static string StatusFor(bool payer, string status, string? payment) => (status, payment) switch
    {
        ("Accepted", "OnHold") => payer ? "Being checked" : "Waiting",
        ("Accepted", "Blocked") => "Not paid",
        ("Accepted", _) => "Paid",
        ("Pending", _) => "Waiting",
        _ => status,
    };

    public async Task<string?> CreateAsync(int requesterId, MoneyRequestFormDto dto)
    {
        if (dto.Amount is < 0.01m or > 1_000_000m || decimal.Round(dto.Amount, 2) != dto.Amount)
            return "Enter an amount from $0.01 to $1,000,000 with no more than two decimals.";

        var number = Regex.Replace(dto.Account ?? "", "[ -]", "").ToUpperInvariant();   // "nb 00000001-01" becomes "NB0000000101"
        var mine = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.CustomerId == requesterId && a.Status == "Active");
        if (mine is null) return "Your account is not active.";
        var payer = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.AccountNumber == number && a.Status == "Active");
        if (payer is null) return "No active NorthBank account has this number.";
        if (payer.AccountType == "Company") return "A company cannot answer money requests.";   // nobody logs in as a company
        if (payer.CustomerId == requesterId) return "You cannot ask yourself for money.";

        var name = await db.Users.Where(u => u.UserId == requesterId).Select(u => u.FullName).SingleAsync();
        db.MoneyRequests.Add(new MoneyRequest
        {
            RequesterId = requesterId, PayerId = payer.CustomerId, Amount = dto.Amount, CreatedAt = DateTime.UtcNow,
        });
        db.Notifications.Add(Notification.For(payer.CustomerId, $"{name} asks you for {dto.Amount:C}.", Page));
        try
        {
            await db.SaveChangesAsync();   // the request and the message together
            return null;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            db.ChangeTracker.Clear();   // the refused rows must not be saved later
            return "You already have a waiting request to this account. Cancel it first to ask again.";
        }
    }

    public async Task<string?> DeclineAsync(int payerId, int requestId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (await CloseAsync(Waiting(requestId).Where(r => r.PayerId == payerId), "Declined") == 0) return Closed;

        var request = await db.MoneyRequests.AsNoTracking().SingleAsync(r => r.MoneyRequestId == requestId);
        var number = await db.Accounts.Where(a => a.CustomerId == payerId).Select(a => a.AccountNumber).SingleAsync();
        db.Notifications.Add(Notification.For(request.RequesterId, $"Your request for {request.Amount:C} to account {number} was declined.", Page));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return null;
    }

    public async Task<string?> CancelAsync(int requesterId, int requestId) =>
        await CloseAsync(Waiting(requestId).Where(r => r.RequesterId == requesterId), "Cancelled") == 0 ? Closed : null;

    // ONE SQL statement: only the first answer finds the request still Pending
    private static Task<int> CloseAsync(IQueryable<MoneyRequest> request, string status) =>
        request.ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, status).SetProperty(r => r.AnsweredAt, DateTime.UtcNow));

    public async Task<SendResult> AcceptAsync(int payerId, int requestId, string? pin)
    {
        // the amount and the receiver come from the database, never from the form
        var request = await (from r in Waiting(requestId)
                             where r.PayerId == payerId
                             join a in db.Accounts on r.RequesterId equals a.CustomerId
                             join u in db.Users on r.RequesterId equals u.UserId
                             select new { r.Amount, a.AccountNumber, u.FullName }).SingleOrDefaultAsync();
        if (request is null) return new SendResult(SendOutcome.Refused, Closed);
        if (await pins.CheckAsync(payerId, pin) is { } wrong) return new SendResult(SendOutcome.Refused, wrong);

        var recipient = request.FullName.Length > 100 ? request.FullName[..100] : request.FullName;   // a transfer keeps up to 100 characters
        // SendAsync changes the request to Accepted together with the money, so it can be paid only once
        return await transfers.SendAsync(payerId, new TransferDto
        {
            Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)), Recipient = recipient, Bank = "NorthBank",
            Destination = request.AccountNumber, Amount = request.Amount, CategoryId = FriendsCategoryId,
        }, requestId);
    }
}
