using Microsoft.EntityFrameworkCore;

namespace NorthBank.Web.Models;

// one customer asks another for money. No money moves until the payer accepts with their PIN.
public class MoneyRequest
{
    public int MoneyRequestId { get; set; }
    public int RequesterId { get; set; }               // the customer who asked and gets the money
    public int PayerId { get; set; }                   // the customer who was asked: only they may answer
    [Precision(18, 2)]
    public decimal Amount { get; set; }
    public string Status { get; set; } = "Pending";    // Pending / Accepted / Declined / Cancelled
    public string? TransactionRef { get; set; }        // the payment, once accepted. Whether it is on hold is read from that transaction.
    public DateTime CreatedAt { get; set; }
    public DateTime? AnsweredAt { get; set; }
}
