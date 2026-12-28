using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

// the companies customers can subscribe to; only a manager may change them
public interface ICompanyService
{
    Task<List<CompanyRowDto>> GetAsync();

    // null = done, otherwise why not. The manager comes from the cookie, never from the form.
    Task<string?> SaveAsync(CompanyFormDto dto, int managerId);                       // PlanId 0 = add; the account can be at another bank
    Task<string?> SetStoppedAsync(int planId, bool stopped, int managerId);           // stopped = no new subscribers
}
