using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NorthBank.Web.Services;

namespace NorthBank.Web.Controllers;

[Authorize(Roles = "Customer,Admin,Manager")]
public class NotificationController(INotificationService notifications) : Controller
{
    // notifications.js asks this every 10 seconds; Program.cs does not count it as activity
    public const string UnreadPath = "/notification/unread";

    [ResponseCache(NoStore = true)]
    public async Task<IActionResult> Unread() =>
        Json(await notifications.GetUnreadAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!)));
}
