using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.DTOs;

// what the transfer form sends; the "from" account is the customer's only account
public class TransferDto
{
    [Required, RegularExpression("TX-[0-9A-F]{12}")]
    public string Reference { get; set; } = "";   // one-time code from the page, stops double sends

    [Required(ErrorMessage = "Enter the recipient's name."), StringLength(100)]
    public string Recipient { get; set; } = "";

    [Required(ErrorMessage = "Enter the recipient's bank."), StringLength(100)]
    public string Bank { get; set; } = "";

    [Required(ErrorMessage = "Enter the account number or IBAN.")]
    [RegularExpression("(?:[ -]*[A-Za-z0-9]){6,34}[ -]*", ErrorMessage = "Enter a valid account number or IBAN.")]
    public string Destination { get; set; } = "";

    public decimal Amount { get; set; }

    [Required(ErrorMessage = "Choose what this payment is for.")]
    public int? CategoryId { get; set; }
}
