using Microsoft.EntityFrameworkCore;

namespace NorthBank.Web.Models;

public class Subscription
{
    public int SubscriptionId { get; set; }
    public int CustomerId { get; set; }
    public int PlanId { get; set; }
    [Precision(18, 2)]
    public decimal Amount { get; set; }                // the price the customer agreed to
    public DateOnly StartDate { get; set; }            // the first payment; its day (e.g. 31) decides every later date
    public DateOnly NextPaymentDate { get; set; }      // UTC date
    public string Status { get; set; } = "Active";     // Active / Paused / Cancelled
    public string? LastResult { get; set; }            // what happened on the last payment date
    public string PaymentKey { get; set; } = "";       // random, so another customer cannot guess the payment references
    public DateTime CreatedAt { get; set; }

    // the first payment day that is on or after this date. Always counted from StartDate: 31 Jan, 28 Feb, 31 Mar.
    public static DateOnly NextDate(DateOnly start, DateOnly from)
    {
        var months = Math.Max(0, (from.Year - start.Year) * 12 + from.Month - start.Month);
        var date = start.AddMonths(months);
        return date >= from ? date : start.AddMonths(months + 1);
    }
}
