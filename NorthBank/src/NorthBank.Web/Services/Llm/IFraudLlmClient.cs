namespace NorthBank.Web.Services;

public interface IFraudLlmClient
{
    // null = no opinion (any error, bad reply, timeout, 429 or missing key); never "safe"
    Task<LlmOpinion?> AskAsync(string model, RiskFacts facts, CancellationToken ct);
}
