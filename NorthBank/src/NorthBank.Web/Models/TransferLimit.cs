using Microsoft.EntityFrameworkCore;

namespace NorthBank.Web.Models;

// limits the customer sets for themselves. They can only be stricter than the bank's Account.DailyWireLimit.
public class TransferLimit
{
    public int CustomerId { get; set; }
    [Precision(18, 2)]
    public decimal DailyLimit { get; set; }
    [Precision(18, 2)]
    public decimal PerTransferLimit { get; set; }
    public DateTime UpdatedAt { get; set; }
}
