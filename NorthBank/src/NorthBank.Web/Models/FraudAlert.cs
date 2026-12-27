using Microsoft.EntityFrameworkCore;

namespace NorthBank.Web.Models;

// a transfer that a person has to look at
public class FraudAlert
{
    public long AlertId { get; set; }
    public long TransactionId { get; set; }
    [Precision(4, 3)]
    public decimal CombinedRiskScore { get; set; }
    public string RiskLevel { get; set; } = "";     // Low / Medium / High / Critical
    public string? Indicators { get; set; }
    public string Status { get; set; } = "Pending"; // Pending / InReview / Cleared / Confirmed / FalsePositive
    public DateTime FlaggedAt { get; set; }
    public int? AssignedTo { get; set; }            // the staff member working on it; null = nobody yet

    // the biggest risks need a manager's decision: 90% of the bank's daily limit ($2,500), or a critical score.
    // Most held transfers are $2,000 or more, so a lower amount would send nearly every case to the manager.
    // shortcut: fixed numbers, move them to FraudRules when a manager must change them on the Fraud rules page
    public const decimal ManagerAmount = 2250m;
    public const decimal ManagerScore = 0.90m;
    public static bool NeedsManager(decimal amount, decimal score) => amount >= ManagerAmount || score >= ManagerScore;
}
