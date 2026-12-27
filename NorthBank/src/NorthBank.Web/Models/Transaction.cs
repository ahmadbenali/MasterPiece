using Microsoft.EntityFrameworkCore;

namespace NorthBank.Web.Models;

public class Transaction
{
    public long TransactionId { get; set; }
    public string TransactionRef { get; set; } = "";         // unique
    public int AccountId { get; set; }
    public int? BeneficiaryId { get; set; }
    public int? CounterAccountId { get; set; }               // the other NorthBank account
    public int? PotId { get; set; }                          // a move into or out of a savings pot; null = any other transaction
    public int? CategoryId { get; set; }                     // what the payment was for; null = not sorted
    public string Direction { get; set; } = "";              // Debit / Credit
    public string TransactionType { get; set; } = "";        // Transfer / Deposit / ...
    public string? Rail { get; set; }                        // Internal / SWIFT / ...
    [Precision(18, 2)]
    public decimal Amount { get; set; }
    public string? Description { get; set; }
    public string? CounterpartyName { get; set; }
    public string Status { get; set; } = "Completed";        // Pending / Completed / OnHold / ...
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
