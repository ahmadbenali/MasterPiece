using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

// the customer id comes from the cookie, never from the form. A string result: null = done, otherwise why not.
public interface ICardService
{
    Task<CardDto?> GetAsync(int customerId);   // null = no card yet
    Task<string?> FreezeAsync(int customerId);
    Task<string?> UnfreezeAsync(int customerId, string? currentPassword);
    Task<string?> SaveSettingsAsync(int customerId, CardSettingsFormDto dto);
}
