using Microsoft.EntityFrameworkCore;

namespace NorthBank.Web.Models;

// a company a customer can subscribe to; its account receives the money every month
public class SubscriptionPlan
{
    public int PlanId { get; set; }
    public string Name { get; set; } = "";
    [Precision(18, 2)]
    public decimal Amount { get; set; }
    public string AccountNumber { get; set; } = "";   // cleaned: capitals, no spaces or dashes; it can be at another bank
    public bool IsStopped { get; set; }   // no new subscribers; current ones keep paying
}
