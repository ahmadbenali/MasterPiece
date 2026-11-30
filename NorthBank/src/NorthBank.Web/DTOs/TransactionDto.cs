namespace NorthBank.Web.DTOs;

// one line in the customer's history
public record TransactionDto(DateTime CreatedAt, string Description, string Direction, decimal Amount, string Status);
