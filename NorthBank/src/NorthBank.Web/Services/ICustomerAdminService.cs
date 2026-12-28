using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface ICustomerAdminService
{
    Task<ManagementDto> GetAsync();
    Task<List<ApplicationDto>> GetApplicationsAsync();   // waiting first (oldest on top), then rejected

    // null = done, otherwise why nothing happened. The staff member comes from the cookie, never from the form.
    Task<string?> SetCustomerActiveAsync(int customerId, bool active, int staffUserId, string staffRole);   // suspended = cannot log in
    Task<string?> SetAccountActiveAsync(int accountId, bool active, int staffUserId, string staffRole);     // suspended = no money in or out
    Task<string?> SetDailyLimitAsync(int customerId, decimal? limit, string? reason, int managerId);        // the bank's limit for this customer
    Task<string?> ApproveAsync(int customerId, int staffUserId, string staffRole);   // also for a rejected customer
    Task<string?> RejectAsync(int customerId, string? reason, int staffUserId, string staffRole);   // the customer sees the reason
}
