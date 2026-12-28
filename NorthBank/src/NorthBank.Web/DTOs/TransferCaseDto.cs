using NorthBank.Web.Services;

namespace NorthBank.Web.DTOs;

// everything the bank knows about one sent transfer, for the Investigation, AI assessment and Decision pages
public record TransferCaseDto(
    long TransactionId, string Reference, DateTime CreatedAt, string Status, decimal Amount, string Rail,
    int SenderId, string SenderName, string SenderAccount,
    string Recipient, string RecipientAccount, string RecipientBank,
    decimal? Score, string? Level,          // null = the rules never scored it
    IReadOnlyList<RiskFactor> Factors,
    RiskFacts? Facts,                       // the raw numbers behind the score; null on transfers made before they were saved
    IReadOnlyList<ModelOpinionDto> Opinions,
    IReadOnlyList<CaseLoginDto> Logins,     // the sender's logins in the 24 hours before the transfer, oldest first
    string? CustomerResponse,               // Recognized / NotRecognized; null = no answer
    long? CaseId,                           // null = never held
    bool NeedsManager,                      // only a manager can decide it
    int? AssignedToId, string? AssignedTo,                     // the staff member who took the case; null = nobody, or never held
    string? DecidedBy, DateTime? DecidedAt,
    CaseQueueDto? Queue,                    // null when the transfer is not on hold
    OpinionSummaryDto? Summary)             // null = not written (yet)
{
    public string? OpinionComparison => ModelOpinionDto.Compare(Opinions);
}

// where this transfer is among all held ones, highest rule score first; null = no transfer on that side
public record CaseQueueDto(int Position, int Total, long? PreviousId, long? NextId);

public record CaseLoginDto(DateTime At, bool IsSuccessful);
