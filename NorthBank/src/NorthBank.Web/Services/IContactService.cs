using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface IContactService
{
    Task SendAsync(ContactFormDto dto);   // a visitor sends a message

    Task<ContactInboxDto> GetAsync();   // the staff inbox

    // null = done, otherwise why nothing happened. The staff member comes from the cookie, never from the form.
    Task<string?> MarkHandledAsync(long id, int staffUserId, string staffRole);
}
