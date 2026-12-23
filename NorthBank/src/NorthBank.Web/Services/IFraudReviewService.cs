using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface IFraudReviewService
{
    Task<List<HeldTransferDto>> GetHeldAsync();   // transfers waiting for a person, oldest first

    Task<List<HeldTransferDto>> GetFlaggedAsync(int take);   // transfers the rules scored Medium or High, newest first

    Task<List<StreamRowDto>> GetStreamAsync(int take);   // the newest money movements, newest first

    // one sent transfer; without an id: the riskiest held one, or else the newest flagged one. null = not found
    Task<TransferCaseDto?> GetCaseAsync(long? id);

    Task<OverviewDto> GetOverviewAsync();   // the numbers on the admin overview

    Task<ReportDto> GetReportAsync();   // the numbers on the Reports page

    Task<MenuCountsDto> GetMenuCountsAsync();   // how many rows Stream and Flagged have in total

    // null = done, otherwise why nothing happened. The reviewer comes from the cookie, never from the form.
    Task<string?> ApproveAsync(long transactionId, int reviewerUserId, string reviewerRole, string? reason);   // the reason is required and becomes a case note
    Task<string?> RejectAsync(long transactionId, int reviewerUserId, string reviewerRole, string? reason);
}
