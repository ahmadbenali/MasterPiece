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
}
