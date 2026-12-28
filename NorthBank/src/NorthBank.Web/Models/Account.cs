using Microsoft.EntityFrameworkCore;

namespace NorthBank.Web.Models;

public class Account
{
    public int AccountId { get; set; }
    public int CustomerId { get; set; }
    public string AccountNumber { get; set; } = "";
    public string AccountType { get; set; } = "Checking";   // Checking / Savings / Company (receives subscription payments; nobody logs in)
    [Precision(18, 2)]
    public decimal Balance { get; set; }
    [Precision(18, 2)]
    public decimal? DailyWireLimit { get; set; }
    public string Status { get; set; } = "Active";   // Active / Inactive / Suspended / Frozen / Closed
    public DateTime OpenedAt { get; set; }

    // the one place that decides how a new account looks
    public static Account Open(int customerId, string type, decimal balance = 0) => new()
    {
        CustomerId = customerId,
        AccountType = type,
        AccountNumber = $"NB{customerId:D8}{type switch { "Savings" => "02", "Company" => "03", _ => "01" }}",   // e.g. NB0000000401
        Balance = balance,
        DailyWireLimit = 2500,
        OpenedAt = DateTime.UtcNow,
    };
}
