using NorthBank.Web.Models;

namespace NorthBank.Web.DTOs;

// the admin "Case management" page: one case per held transfer
public record CasesDto(IReadOnlyList<OpenCaseDto> Open, IReadOnlyList<ClosedCaseDto> Closed, int ClosedToday);

public record OpenCaseDto(
    long CaseId, long TransactionId, string Customer, decimal Amount, string Recipient, decimal Score, DateTime OpenedAt,
    string? CustomerResponse, int? AssignedToId, string? AssignedTo)   // AssignedTo null = nobody works on it yet
{
    public bool NeedsManager => FraudAlert.NeedsManager(Amount, Score);
}

public record ClosedCaseDto(long CaseId, long TransactionId, string Customer, decimal Amount, string Status, string DecidedBy, DateTime DecidedAt);
