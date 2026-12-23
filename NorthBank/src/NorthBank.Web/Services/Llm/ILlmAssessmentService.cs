namespace NorthBank.Web.Services;

public interface ILlmAssessmentService
{
    // asks the models that have not answered yet about recent Medium/High transfers; returns how many opinions were saved
    Task<int> AssessPendingAsync(CancellationToken ct);

    // writes the summary for transfers that have every opinion; returns how many summaries were saved
    Task<int> SummarizePendingAsync(CancellationToken ct);
}
