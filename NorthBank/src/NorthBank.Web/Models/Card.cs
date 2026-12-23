using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;

namespace NorthBank.Web.Models;

// one debit card per account. Only the last 4 digits exist: there is no full number to steal.
public class Card
{
    public const decimal MaxDailyLimit = 2500;

    public int CardId { get; set; }
    public int AccountId { get; set; }
    public string Last4 { get; set; } = "";
    public DateOnly ExpiresOn { get; set; }              // the last day the card works
    public string Status { get; set; } = "Active";       // Active / Frozen
    public bool OnlinePaymentsEnabled { get; set; } = true;
    public bool ContactlessEnabled { get; set; } = true;
    [Precision(18, 2)]
    public decimal DailySpendingLimit { get; set; } = MaxDailyLimit;
    public DateTime IssuedAt { get; set; }

    // the one place that decides how a new card looks
    public static Card Issue(int accountId)
    {
        var now = DateTime.UtcNow;
        return new Card
        {
            AccountId = accountId,
            Last4 = RandomNumberGenerator.GetInt32(10000).ToString("D4"),
            ExpiresOn = new DateOnly(now.Year + 4, now.Month, 1).AddMonths(1).AddDays(-1),
            IssuedAt = now,
        };
    }
}
