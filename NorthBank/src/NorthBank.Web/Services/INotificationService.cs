using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

public interface INotificationService
{
    Task<int> CountUnreadAsync(int userId);                // the number on the bell
    Task<List<NotificationDto>> OpenAsync(int userId);     // the latest 50, newest first; marks everything as read
}
