using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.DTOs;

// one row on the manager's "Subscription companies" page; no owner and no type = an account at another bank
public record CompanyRowDto(int PlanId, string Name, decimal Price, string? Owner, string AccountNumber, string? AccountType, int Subscribers, bool IsStopped);

public class CompanyFormDto
{
    public int PlanId { get; set; }   // 0 = a new company

    [Required(ErrorMessage = "Enter the name customers will see.")]
    [StringLength(100, ErrorMessage = "The name is too long.")]
    public string Name { get; set; } = "";

    [Range(typeof(decimal), "0.01", "2500", ParseLimitsInInvariantCulture = true, ErrorMessage = "The price must be from $0.01 to $2,500.")]
    public decimal Price { get; set; }

    public string? AccountNumber { get; set; }   // only for a new company
}
