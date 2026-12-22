namespace NorthBank.Web.DTOs;

// a held transfer the customer has not answered yet
public record PendingConfirmationDto(long TransactionId, string Reference, DateTime CreatedAt, decimal Amount, string Recipient, string RecipientAccount);

// one row on the admin "Customer confirmations" page; Response is null when there is no answer
public record ConfirmationRowDto(
    long TransactionId, string Reference, string Customer, decimal Amount, string Status, string? Response, DateTime? RespondedAt);
