using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Controllers;

public class HomeController(IContactService contact) : Controller
{
    public const string ContactLimit = "contact";

    // the public page is for visitors; a logged-in user goes to their own home page (role name = controller name)
    public IActionResult Index() =>
        User.FindFirstValue(ClaimTypes.Role) is { } role ? RedirectToAction("Index", role) : View();

    // home.js sends the contact form and reads the answer: error = null means it is saved
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(ContactLimit)]
    public async Task<IActionResult> Contact(ContactFormDto dto)
    {
        if (!ModelState.IsValid) return Json(new { error = ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage });
        await contact.SendAsync(dto);
        return Json(new { error = (string?)null });
    }

    public IActionResult PoweredBy() => View();

    public IActionResult Welcome() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
