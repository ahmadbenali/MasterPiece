namespace NorthBank.Web.Models;

// the limits a manager can change on the Fraud rules page. The table has one row; these starting values are seeded into it.
public class FraudRule
{
    public int RuleId { get; set; } = 1;
    public decimal HoldScore { get; set; } = 0.70m;      // this score or more = High = the transfer is held
    public decimal LargeAmount { get; set; } = 1000m;    // this amount or more = LargeAmount
    public int FastTransfers { get; set; } = 3;          // this many transfers in 10 minutes = ManyTransfersFast

    // a transfer of this amount or more is always held (RiskScorer), and only a manager can decide it.
    // A held transfer with this score or more also needs a manager.
    public decimal ManagerAmount { get; set; } = 2250m;
    public decimal ManagerScore { get; set; } = 0.90m;
    public bool NeedsManager(decimal amount, decimal score) => amount >= ManagerAmount || score >= ManagerScore;

    public int Version { get; set; } = 1;                // goes up with every save, so an old page cannot overwrite a newer change
}
