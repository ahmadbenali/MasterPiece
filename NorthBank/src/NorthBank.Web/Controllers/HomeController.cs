using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using NorthBank.Web.Models;

namespace NorthBank.Web.Controllers;

public class HomeController : Controller
{
    // the public page is for visitors; a logged-in user goes to their own home page (role name = controller name)
    public IActionResult Index() =>
        User.FindFirstValue(ClaimTypes.Role) is { } role ? RedirectToAction("Index", role) : View();

    public IActionResult PoweredBy() => View();

    public IActionResult Welcome() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
