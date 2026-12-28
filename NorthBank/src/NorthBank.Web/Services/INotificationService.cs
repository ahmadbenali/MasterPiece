using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface INotificationService
{
    Task<int> CountUnreadAsync(int userId);                // the number on the bell
    Task<UnreadDto> GetUnreadAsync(int userId);            // the same number and the newest message, for the sound
    Task<List<NotificationDto>> OpenAsync(int userId);     // the latest 50, newest first; marks everything as read
}
