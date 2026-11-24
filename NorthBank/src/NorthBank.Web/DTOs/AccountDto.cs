namespace NorthBank.Web.DTOs;

public record AccountDto(int AccountId, string AccountNumber, string AccountType, string Status,
    decimal Balance, decimal? DailyWireLimit);
