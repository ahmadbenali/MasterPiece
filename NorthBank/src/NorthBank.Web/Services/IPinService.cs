using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

// the 4-digit PIN a customer types to send money; string? = null when done, otherwise why not
public interface IPinService
{
    Task<bool> HasPinAsync(int customerId);
    Task CreateAsync(int customerId, string pin);   // only the first PIN; it never replaces one
    Task<string?> ChangeAsync(int customerId, ChangePinDto dto);
    Task<string?> CheckAsync(int customerId, string? pin);
}
