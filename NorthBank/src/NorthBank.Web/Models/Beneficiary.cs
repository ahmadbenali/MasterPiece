namespace NorthBank.Web.Models;

// someone a customer has sent money to
public class Beneficiary
{
    public int BeneficiaryId { get; set; }
    public int CustomerId { get; set; }
    public string FullName { get; set; } = "";
    public string? BankName { get; set; }
    public string AccountOrIban { get; set; } = "";   // cleaned: capitals, no spaces or dashes
    public DateTime CreatedAt { get; set; }
}
