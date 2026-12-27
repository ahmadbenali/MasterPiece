using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface IPotService
{
    Task<PotsPageDto> GetPageAsync(int customerId, PotFormDto? form = null);   // form = what was typed, after a refusal
    // null = it worked, otherwise the reason
    Task<string?> CreateAsync(int customerId, PotFormDto dto);
    Task<string?> MoveAsync(int customerId, PotMoveDto dto);
    Task<string?> DeleteAsync(int customerId, int potId);   // the money in it goes back to the account
}
