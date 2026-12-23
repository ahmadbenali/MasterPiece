using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface IFraudLlmClient
{
    // null = no opinion (any error, bad reply, timeout, 429 or missing key); never "safe"
    Task<LlmOpinion?> AskAsync(string model, RiskFacts facts, CancellationToken ct);

    // a short text about opinions that are already saved; null = no summary, for the same reasons
    Task<string?> SummarizeAsync(string model, IReadOnlyList<ModelOpinionDto> opinions, CancellationToken ct);
}
