using Microsoft.EntityFrameworkCore;

namespace NorthBank.Web.Models;

// one model's opinion about one transfer
public class FraudAssessment
{
    public long AssessmentId { get; set; }
    public long TransactionId { get; set; }
    public int ModelId { get; set; }
    [Precision(4, 3)]
    public decimal RiskScore { get; set; }
    public string RiskLevel { get; set; } = "";     // Low / Medium / High / Critical
    [Precision(5, 2)]
    public decimal? Confidence { get; set; }
    public string? Reasoning { get; set; }
    public string? Recommendation { get; set; }
    public string? Features { get; set; }           // Rules row only: the raw numbers (RiskFacts as JSON) the LLMs get, never names or accounts
    public DateTime AssessedAt { get; set; }
    public List<AssessmentFactor> Factors { get; set; } = [];
}
