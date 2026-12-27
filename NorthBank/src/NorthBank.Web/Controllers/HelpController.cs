using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NorthBank.Web.DTOs;
using NorthBank.Web.Services;

namespace NorthBank.Web.Controllers;

// the Help panel on every page (help.js). It answers questions and never changes anything.
[Authorize(Roles = "Customer,Admin,Manager")]
public class HelpController(IHelpService help, IPinService pins) : Controller
{
    public const string RateLimit = "help";
    public const int QuestionsPerMinute = 8;

    // who asks comes from the cookie, never from the request
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Role => User.FindFirstValue(ClaimTypes.Role)!;

    public IActionResult Suggestions(string? page) => Json(HelpLibrary.Suggestions(Role, page));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimit)]
    public async Task<IActionResult> Ask([FromBody] HelpQuestionDto? dto, CancellationToken ct)
    {
        if (dto is null || !ModelState.IsValid)
            return BadRequest(new { error = ModelState.Values.SelectMany(v => v.Errors).FirstOrDefault()?.ErrorMessage is { Length: > 0 } e ? e : "Type a question." });
        // the same rule as every customer page: the PIN comes first
        if (Role == "Customer" && !await pins.HasPinAsync(UserId)) return BadRequest(new { error = "Create your PIN first." });
        return Json(await help.AskAsync(Role, UserId, dto, ct));
    }
}
