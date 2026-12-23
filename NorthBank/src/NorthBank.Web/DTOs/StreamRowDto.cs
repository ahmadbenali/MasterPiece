namespace NorthBank.Web.DTOs;

// one money movement in the admin live stream; Score and Level are empty when the rules never scored it (deposits)
public record StreamRowDto(long TransactionId, int AccountId, string Reference, DateTime CreatedAt, string Customer,
    string Type, string Rail, decimal Amount, string Status, decimal? Score, string? Level);
