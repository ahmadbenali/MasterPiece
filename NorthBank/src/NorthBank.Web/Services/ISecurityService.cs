using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

// the customer's Security page; ending a login is in IAuthService
public interface ISecurityService
{
    Task<SecurityPageDto> GetAsync(int customerId, long currentSessionId);
    Task<OtherLoginDto?> GetOtherLoginAsync(int customerId, long currentSessionId);   // "Is this you?"; null = nothing to ask
    Task AnswerLoginAsync(int customerId, long currentSessionId, long sessionId, bool mine);   // not mine = log it out
    Task<string?> SetLimitsAsync(int customerId, TransferLimitsFormDto dto);   // null = done, otherwise why not
}
