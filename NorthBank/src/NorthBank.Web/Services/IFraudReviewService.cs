using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface IFraudReviewService
{
    Task<List<HeldTransferDto>> GetHeldAsync();   // transfers waiting for a person, oldest first

    Task<List<HeldTransferDto>> GetFlaggedAsync(int take);   // transfers the rules scored Medium or High, newest first

    Task<List<StreamRowDto>> GetStreamAsync(int take);   // the newest money movements, newest first

    Task<List<HeldTransferDto>> GetCaseListAsync(int take);   // the same transfers, the ones on hold first

    Task<TransferCaseDto?> GetCaseAsync(long id);   // one sent transfer; null = not found

    Task<OverviewDto> GetOverviewAsync();   // the numbers on the admin overview

    Task<ReportDto> GetReportAsync();   // the numbers on the Reports page

    Task<MenuCountsDto> GetMenuCountsAsync();   // how many rows Stream and Flagged have in total, and how many contact messages are new

    // null = done, otherwise why nothing happened. The reviewer comes from the cookie, never from the form.
    // An agent must have taken the case, and a very large or critical one needs a manager. A manager can decide any case.
    Task<string?> ApproveAsync(long transactionId, int reviewerUserId, string reviewerRole, string? reason);   // the reason is required and becomes a case note
    Task<string?> RejectAsync(long transactionId, int reviewerUserId, string reviewerRole, string? reason);
}
