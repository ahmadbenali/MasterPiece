namespace NorthBank.Web.DTOs;

// everything staff may see about one customer, on /admin/customer/{id}
public record CustomerOverviewDto(
    int CustomerId, string CustomerNumber, string FullName, string Email, string? Phone, string? City,
    string? NationalIdEnd,                       // only the last 4 characters
    string Status, DateTime CreatedAt,
    CustomerAccountDto? Account, CustomerCardDto? Card,
    decimal? OwnDailyLimit, decimal? OwnPerTransferLimit,   // null = the customer set no limits of their own
    decimal InPots, decimal SentLast30Days, int Flagged, int Rejected,
    IReadOnlyList<RecentLoginDto> Logins,
    IReadOnlyList<CustomerFlaggedDto> FlaggedTransfers,
    IReadOnlyList<CustomerMovementDto> Movements,
    IReadOnlyList<CustomerStaffActionDto> StaffActions);

public record CustomerAccountDto(int AccountId, string AccountNumber, string AccountType, decimal Balance, decimal? BankLimit, string Status);

public record CustomerCardDto(string Last4, string Status, DateOnly ExpiresOn);

public record CustomerFlaggedDto(long TransactionId, DateTime CreatedAt, string Recipient, decimal Amount, decimal Score, string Level, string Status);

public record CustomerMovementDto(long TransactionId, DateTime CreatedAt, string Type, string? OtherSide, bool IsIncoming, decimal Amount, string Status)
{
    public bool HasCase => Type == "Transfer" && !IsIncoming;   // Investigation shows sent transfers only

    // a refund keeps the name of the person who never got the money, so "from" would be wrong
    public string Label => OtherSide is null ? Type
        : Type == "Refund" ? $"Refund of transfer to {OtherSide}"
        : $"{Type} {(IsIncoming ? "from" : "to")} {OtherSide}";
}

public record CustomerStaffActionDto(DateTime At, string Staff, string Action, string? Details);
