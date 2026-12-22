namespace NorthBank.Web.Services;

public interface ILlmAssessmentService
{
    // asks the models that have not answered yet about recent Medium/High transfers; returns how many opinions were saved
    Task<int> AssessPendingAsync(CancellationToken ct);
}
