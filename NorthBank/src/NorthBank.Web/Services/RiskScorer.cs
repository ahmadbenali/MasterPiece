using System.Text.RegularExpressions;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services
{
    // the facts about one transfer; the service collects them, the scorer only does the maths
    public record RiskFacts(
        decimal Amount,
        decimal? AverageDebit,                   // average of this customer's completed transfers; null = none yet
        int PriorTransferCount,                  // how many completed transfers they made before
        bool NewRecipient,                       // first time this customer pays this destination
        int TransfersLast10Min,                  // includes this one
        decimal DailyTotalWithThis,              // today's total including this transfer
        decimal? DailyLimit,                     // null = no limit
        int FailedLoginsLast24h,
        int OtherCustomersSameNewRecipient24h);  // other customers who added this destination in the last 24 hours
    
    public record RiskFactor(string Name, decimal Weight)
    {
        // for people: "NewRecipient, LargeAmount" -> "New Recipient, Large Amount"
        public static string Words(string names) => Regex.Replace(names, "(?<=[a-z])(?=[A-Z0-9])", " ");
    }
    public record RiskResult(decimal Score, string Level, IReadOnlyList<RiskFactor> Factors);
    public class RiskScorer
    {
        public static RiskResult Score(RiskFacts f, FraudRule rule)
        {
            // the scoring rules are additive, but the total is capped at 1.0
            var factors = new List<RiskFactor>();
            // helper to add a factor if it applies
            void Add(bool applies, string name, decimal weight)
            {
                if (applies) factors.Add(new RiskFactor(name, weight));
            }

            // a large amount (the manager sets the limit) is Medium by itself, even to a known recipient and even if the customer often sends this much
            // An amount only a manager may approve is always large and always held, whatever the score.
            var forManager = f.Amount >= rule.ManagerAmount;
            var large = forManager || f.Amount >= rule.LargeAmount;
            // a smaller amount can still be unusual for this customer; fewer than 3 past transfers give no useful average.
            // Never both: the amount is counted once.
            var unusual = !large && f.PriorTransferCount >= 3 && f.AverageDebit is decimal avg && f.Amount > 3 * avg;

            Add(large, "LargeAmount", 0.40m);
            Add(unusual, "UnusualAmount", 0.30m);
            Add(f.NewRecipient, "NewRecipient", 0.25m);
            Add(f.TransfersLast10Min >= rule.FastTransfers, "ManyTransfersFast", 0.20m);
            Add(f.DailyLimit is decimal limit && f.DailyTotalWithThis >= 0.8m * limit, "HighDailyTotal", 0.15m);
            Add(f.FailedLoginsLast24h >= 3, "RecentWrongPasswords", 0.15m);
            Add(f.OtherCustomersSameNewRecipient24h >= 3, "PopularNewRecipient", 0.25m);

            var score = Math.Min(1m, factors.Sum(x => x.Weight));
            var level = forManager || score >= rule.HoldScore ? "High" : score >= 0.40m ? "Medium" : "Low";
            return new RiskResult(score, level, factors);
        }
    }
}
