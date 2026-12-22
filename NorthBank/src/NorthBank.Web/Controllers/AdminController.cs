using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NorthBank.Web.DTOs;
using NorthBank.Web.Services;
using System.Security.Claims;
using System.Text;

namespace NorthBank.Web.Controllers;

[Authorize(Roles ="Admin,Manager")]
public class AdminController(IFraudReviewService review, ICustomerAdminService customers, IConfirmationService confirmations,
    ICaseService cases, IAuthService auth, IFraudRuleService rules) : Controller
{
    // who decides comes from the cookie, never from the form
    private int StaffId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string StaffRole => User.FindFirstValue(ClaimTypes.Role)!;

    public async Task<IActionResult> Index() => View(await review.GetOverviewAsync());

    public Task<IActionResult> Assessment(long? id) => Case(id);

    public async Task<IActionResult> Cases() => View(await cases.GetAsync());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TakeCase(long caseId)
    {
        TempData["Message"] = await cases.TakeAsync(caseId, StaffId) ?? $"Case #{caseId} is yours.";
        return RedirectToAction("Cases");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReleaseCase(long caseId)
    {
        TempData["Message"] = await cases.ReleaseAsync(caseId, StaffId, User.IsInRole("Manager")) ?? $"Case #{caseId} is free for somebody else.";
        return RedirectToAction("Cases");
    }

    public async Task<IActionResult> Confirmations() => View(await confirmations.GetAllAsync(100));

    // the logged-in staff member's own badge and latest login tries
    public async Task<IActionResult> Credentials() => View(await auth.GetBadgeAsync(StaffId));

    public Task<IActionResult> Decision(long? id) => Case(id);

    public IActionResult Exit() => View();

    // transfers the rules scored Medium or High, held or not
    public async Task<IActionResult> Flagged() => View(await review.GetFlaggedAsync(100));

    // High-risk transfers waiting for a person: the sender is debited, the receiver is paid only after Approve
    public async Task<IActionResult> Held() => View(await review.GetHeldAsync());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Approve(long transactionId, long? nextId = null) => Decide(transactionId, nextId, approve: true);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Reject(long transactionId, long? nextId = null) => Decide(transactionId, nextId, approve: false);

    private async Task<IActionResult> Decide(long transactionId, long? nextId, bool approve)
    {
        var error = approve
            ? await review.ApproveAsync(transactionId, StaffId, StaffRole)
            : await review.RejectAsync(transactionId, StaffId, StaffRole);

        TempData["Message"] = error ?? (approve ? "Transfer approved." : "Transfer rejected. The sender was refunded.");
        if (nextId is null) return RedirectToAction("Held");

        // sent from the Decision page while more are waiting: open the next one, or stay here if nothing happened
        if (error is null) TempData["Message"] += " This is the next one on hold.";
        return RedirectToAction("Decision", new { id = error is null ? nextId : transactionId });
    }

    public Task<IActionResult> Investigation(long? id) => Case(id);

    // Investigation, Assessment and Decision show the same transfer; MVC picks the view by the action's name
    private async Task<IActionResult> Case(long? id)
    {
        if (await review.GetCaseAsync(id) is { } transfer) return View(transfer);
        return id is null ? RedirectToAction("Flagged") : NotFound();   // no id and nothing flagged: show the empty list
    }

    //means anyone can open this action, even without logging in. It cancels [Authorize].
    [AllowAnonymous]
    public IActionResult Login() => View();

    public async Task<IActionResult> Management() => View(await customers.GetAsync());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCustomerActive(int customerId, bool active)
    {
        TempData["Message"] = await customers.SetCustomerActiveAsync(customerId, active, StaffId, StaffRole)
            ?? (active ? "Customer reactivated." : "Customer suspended. They cannot log in, and an open session ends at the next page.");
        return RedirectToAction("Management");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAccountActive(int accountId, bool active)
    {
        TempData["Message"] = await customers.SetAccountActiveAsync(accountId, active, StaffId, StaffRole)
            ?? (active ? "Account reactivated." : "Account suspended. It cannot send or receive money.");
        return RedirectToAction("Management");
    }

    public async Task<IActionResult> Reports() => View(await review.GetReportAsync());

    // every flagged transfer as a file; the first bytes (BOM) tell Excel that it is UTF-8, so Arabic names stay readable
    public async Task<IActionResult> FlaggedCsv()
    {
        var csv = Services.FlaggedCsv.Build(await review.GetFlaggedAsync(int.MaxValue));
        return File([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv)], "text/csv", "flagged-transfers.csv");
    }

    [Authorize(Roles ="Manager")]
    public async Task<IActionResult> Rules() => View(await rules.GetAsync());

    [HttpPost]
    [Authorize(Roles ="Manager")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveRules(FraudRulesFormDto dto)
    {
        TempData["Message"] = (ModelState.IsValid ? await rules.SaveAsync(dto, StaffId) : FirstError())
            ?? "Rules saved. They apply from the next transfer.";
        return RedirectToAction("Rules");
    }

    // the logged-in staff member's own details
    public async Task<IActionResult> Settings() => View(await auth.GetProfileAsync(StaffId));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(ProfileFormDto dto)
    {
        if (!ModelState.IsValid) return SettingsMessage(FirstError());
        await auth.UpdateProfileAsync(StaffId, dto);
        await RefreshCookieAsync();
        return SettingsMessage("Your details were saved.");
    }

    // the popup on the settings page calls these three; error = null means it worked
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckPassword(string currentPassword) =>
        Json(new { error = ModelState.IsValid ? await auth.CheckPasswordAsync(StaffId, currentPassword) : FirstError() });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeEmail(ChangeEmailDto dto)
    {
        var error = ModelState.IsValid ? await auth.ChangeEmailAsync(StaffId, dto) : FirstError();
        if (error is null) await RefreshCookieAsync();
        return Json(new { error });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordDto dto) =>
        Json(new { error = ModelState.IsValid ? await auth.ChangePasswordAsync(StaffId, dto, User.SessionId()) : FirstError() });

    private string FirstError() => ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage;

    private RedirectToActionResult SettingsMessage(string message)
    {
        TempData["Message"] = message;
        return RedirectToAction("Settings");
    }

    // the name and email are inside the cookie, so write it again after they change; keep "Remember me" as it was
    private async Task RefreshCookieAsync()
    {
        var remember = (await HttpContext.AuthenticateAsync()).Properties?.IsPersistent ?? false;
        var me = await auth.GetProfileAsync(StaffId);
        await HttpContext.SignInUserAsync(new UserDto(StaffId, me.FullName, me.Email, me.Role, User.SessionId()), remember);
    }

    // the newest money movements from the database
    public async Task<IActionResult> Stream() => View(await review.GetStreamAsync(100));
}
