namespace NorthBank.Web.DTOs;

// one transfer in the admin Held or Flagged list
public record HeldTransferDto(long TransactionId, DateTime CreatedAt, string SenderName, string Recipient,
    decimal Amount, decimal Score, string Level, string Reasons, IReadOnlyList<ModelOpinionDto> Opinions, string Status);
