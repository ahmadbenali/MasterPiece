namespace NorthBank.Web.DTOs;

public record AccountDto(int AccountId, string AccountNumber, string AccountType, string Status,
    decimal Balance, decimal? DailyWireLimit, decimal? PerTransferLimit,   // the customer's own limits if they set them
    decimal InPots);   // money in savings pots; it is not part of Balance
