using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.DTOs;

// what the cash desk form sends; who did it comes from the cookie
public class CashFormDto
{
    [Required]
    public string Reference { get; set; } = "";   // one-time code from the page, stops a double click

    [Required(ErrorMessage = "Enter the account number.")]
    public string AccountNumber { get; set; } = "";

    [Required(ErrorMessage = "Choose deposit or withdrawal.")]
    public string Type { get; set; } = "";        // Deposit / Withdrawal

    public decimal Amount { get; set; }

    [Required(ErrorMessage = "Enter a reason."), StringLength(200)]
    public string Reason { get; set; } = "";
}

public record CashDeskPageDto(CashFormDto Form, IReadOnlyList<CashRowDto> Latest);

public record CashRowDto(DateTime At, string Staff, string AccountNumber, string Owner, string Type, decimal Amount, string Reason);
