using System.ComponentModel.DataAnnotations;

namespace NorthBank.Web.DTOs;

// what the "Ask for money" form sends
public class MoneyRequestFormDto
{
    [Required(ErrorMessage = "Enter the NorthBank account number."), StringLength(40)]
    public string Account { get; set; } = "";

    [Range(0.01, 1_000_000, ErrorMessage = "Enter an amount from $0.01 to $1,000,000.")]
    public decimal Amount { get; set; }
}

// Status is already the word this person may see
public record MoneyRequestRowDto(int Id, string Who, string AccountNumber, decimal Amount, DateTime CreatedAt, string Status, bool IsWaiting);

public record MoneyRequestsPageDto(List<MoneyRequestRowDto> AskedOfMe, List<MoneyRequestRowDto> AskedByMe, MoneyRequestFormDto Form);
