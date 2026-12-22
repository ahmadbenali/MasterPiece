namespace NorthBank.Web.Models;

// the limits a manager can change on the Fraud rules page. The table has one row; these starting values are seeded into it.
public class FraudRule
{
    public int RuleId { get; set; } = 1;
    public decimal HoldScore { get; set; } = 0.70m;      // this score or more = High = the transfer is held
    public decimal LargeAmount { get; set; } = 1000m;    // this amount or more = LargeAmount
    public int FastTransfers { get; set; } = 3;          // this many transfers in 10 minutes = ManyTransfersFast
    public int Version { get; set; } = 1;                // goes up with every save, so an old page cannot overwrite a newer change
}
