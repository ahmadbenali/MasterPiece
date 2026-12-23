using Microsoft.EntityFrameworkCore;

namespace NorthBank.Web.Models;

// one reason inside an opinion, e.g. NewRecipient +0.25
public class AssessmentFactor
{
    public long FactorId { get; set; }
    public long AssessmentId { get; set; }
    public string FactorName { get; set; } = "";
    [Precision(4, 3)]
    public decimal Weight { get; set; }
}
