using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

// the customer's Security page; ending a login is in IAuthService
public interface ISecurityService
{
    Task<SecurityPageDto> GetAsync(int customerId, long currentSessionId);
    Task<string?> SetLimitsAsync(int customerId, TransferLimitsFormDto dto);   // null = done, otherwise why not
}
