using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

// a case is the alert of a held transfer. It closes by itself when staff approve or reject the transfer.
public interface ICaseService
{
    Task<CasesDto> GetAsync();

    // null = done, otherwise why not. The staff member comes from the cookie, never from the form.
    Task<string?> TakeAsync(long caseId, int staffUserId);                          // only when nobody has it
    Task<string?> ReleaseAsync(long caseId, int staffUserId, bool isManager);       // your own case; a manager can release any
}
