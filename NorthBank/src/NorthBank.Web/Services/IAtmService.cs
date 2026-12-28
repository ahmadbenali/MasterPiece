using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface IAtmService
{
    Task<List<AtmDto>> GetAsync(DateTime utcNow);

    // for the manager's page. null = done, otherwise why not. The manager comes from the cookie, never from the form.
    Task<List<AtmAdminRowDto>> GetForManagerAsync();
    Task<string?> SaveAsync(AtmFormDto dto, int managerId);   // AtmId 0 = add
    Task<string?> DeleteAsync(int atmId, int managerId);
}
