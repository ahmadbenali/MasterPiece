using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface ICustomerAdminService
{
    Task<ManagementDto> GetAsync();

    // null = done, otherwise why nothing happened. The staff member comes from the cookie, never from the form.
    Task<string?> SetCustomerActiveAsync(int customerId, bool active, int staffUserId, string staffRole);   // suspended = cannot log in
    Task<string?> SetAccountActiveAsync(int accountId, bool active, int staffUserId, string staffRole);     // suspended = no money in or out
}
