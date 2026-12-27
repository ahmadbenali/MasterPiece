namespace NorthBank.Web.DTOs;

// the two lists on the admin "Customers & accounts" page
public record ManagementDto(IReadOnlyList<CustomerRowDto> Customers, IReadOnlyList<AccountRowDto> Accounts);

public record CustomerRowDto(int UserId, string FullName, string Email, string Status);

public record AccountRowDto(int AccountId, string AccountNumber, string AccountType, string Owner, decimal Balance, decimal InPots, string Status);
