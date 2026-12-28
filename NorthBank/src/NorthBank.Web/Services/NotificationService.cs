using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

// reads the messages; the services that move the money, and CaseService for staff, write them
public class NotificationService(NorthBankDbContext db) : INotificationService
{
    public Task<int> CountUnreadAsync(int userId) =>
        db.Notifications.CountAsync(n => n.UserId == userId && n.ReadAt == null);

    public async Task<UnreadDto> GetUnreadAsync(int userId) =>
        await db.Notifications.Where(n => n.UserId == userId && n.ReadAt == null)
            .GroupBy(n => n.UserId).Select(g => new UnreadDto(g.Count(), g.Max(n => n.NotificationId))).SingleOrDefaultAsync() ?? new UnreadDto(0, 0);

    public async Task<List<NotificationDto>> OpenAsync(int userId)
    {
        var rows = await db.Notifications.AsNoTracking().Where(n => n.UserId == userId)
            .OrderByDescending(n => n.NotificationId).Take(50).ToListAsync();

        // only up to the newest one shown: a message that arrives right now stays unread
        if (rows.Count > 0)
        {
            var newest = rows[0].NotificationId;
            await db.Notifications.Where(n => n.UserId == userId && n.ReadAt == null && n.NotificationId <= newest)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, DateTime.UtcNow));
        }
        return rows.Select(n => new NotificationDto(n.Message, n.Link, n.CreatedAt, IsNew: n.ReadAt is null)).ToList();
    }
}
