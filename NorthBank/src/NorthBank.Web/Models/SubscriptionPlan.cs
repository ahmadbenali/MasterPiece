using Microsoft.EntityFrameworkCore;

namespace NorthBank.Web.Models;

// a company a customer can subscribe to; its NorthBank account receives the money every month
public class SubscriptionPlan
{
    public int PlanId { get; set; }
    public string Name { get; set; } = "";
    [Precision(18, 2)]
    public decimal Amount { get; set; }
    public int AccountId { get; set; }
}
