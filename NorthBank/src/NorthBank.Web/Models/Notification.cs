namespace NorthBank.Web.Models;

// one message for one customer or staff member, saved in the same database transaction as the event it tells about
public class Notification
{
    public long NotificationId { get; set; }
    public int UserId { get; set; }
    public string Message { get; set; } = "";
    public string Link { get; set; } = "";       // a page of this website, written by the server, e.g. /customer/history
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }        // null = not read yet

    public static Notification For(int userId, string message, string link = "/customer/history") => new()
    {
        UserId = userId, Message = message, Link = link, CreatedAt = DateTime.UtcNow,
    };
}
