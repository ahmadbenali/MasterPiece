using Microsoft.EntityFrameworkCore;

namespace NorthBank.Web.Models;

// money a customer puts aside for a goal, for example "Laptop, $800". It is not in Account.Balance any more,
// so nothing can spend it. Every move has a row in Transactions with this PotId.
public class SavingsPot
{
    public int PotId { get; set; }
    public int CustomerId { get; set; }                // the owner: only they may see or change it
    public string Name { get; set; } = "";
    [Precision(18, 2)]
    public decimal GoalAmount { get; set; }
    [Precision(18, 2)]
    public decimal Balance { get; set; }
    public string Status { get; set; } = "Open";       // Open / Closed. A deleted pot is Closed, because old transactions point to it.
    public DateTime CreatedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
}
