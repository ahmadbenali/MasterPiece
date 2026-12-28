using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;
using System.Security.Claims;
using System.Text;

namespace NorthBank.Web.Controllers;

[Authorize(Roles ="Admin,Manager")]
public class AdminController(IFraudReviewService review, ICustomerAdminService customers, IConfirmationService confirmations,
    ICaseService cases, IAuthService auth, IFraudRuleService rules, ICashDeskService cash, INotificationService notifications,
    IContactService contact, ICustomerOverviewService overview) : Controller
{
    // who decides comes from the cookie, never from the form
    private int StaffId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string StaffRole => User.FindFirstValue(ClaimTypes.Role)!;

    public async Task<IActionResult> Index() => View(await review.GetOverviewAsync());

    public Task<IActionResult> Assessment(long? id) => Case(id);

    public async Task<IActionResult> Cases() => View(await cases.GetAsync());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TakeCase(long caseId, long? transactionId = null)
    {
        TempData["Message"] = await cases.TakeAsync(caseId, StaffId) ?? $"Case #{caseId} is yours.";
        return transactionId is null ? RedirectToAction("Cases") : RedirectToAction("Decision", new { id = transactionId });   // back to the page they came from
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReleaseCase(long caseId)
    {
        TempData["Message"] = await cases.ReleaseAsync(caseId, StaffId, User.IsInRole("Manager")) ?? $"Case #{caseId} is free for somebody else.";
        return RedirectToAction("Cases");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Manager")]
    public async Task<IActionResult> AssignCase(long caseId, int agentId)
    {
        TempData["Message"] = await cases.AssignAsync(caseId, agentId, StaffId) ?? $"Case #{caseId} has a new owner.";
        return RedirectToAction("Cases");
    }

    public async Task<IActionResult> CashDesk() => View(await cash.GetAsync());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CashDesk(CashFormDto dto)
    {
        var error = ModelState.IsValid ? await cash.RecordAsync(dto, StaffId) : FirstError();
        TempData["Message"] = error ?? $"{dto.Type} of {dto.Amount:C} recorded.";
        return error is null ? RedirectToAction("CashDesk") : View(await cash.GetAsync(dto));   // refused: keep what was typed
    }

    public async Task<IActionResult> Confirmations() => View(await confirmations.GetAllAsync(100));

    public async Task<IActionResult> Notifications() => View(await notifications.OpenAsync(StaffId));

    public Task<IActionResult> Decision(long? id) => Case(id);

    public IActionResult Exit() => View();

    // transfers the rules scored Medium or High, held or not
    public async Task<IActionResult> Flagged() => View(await review.GetFlaggedAsync(100));

    // High-risk transfers waiting for a person: the sender is debited, the receiver is paid only after Approve
    public async Task<IActionResult> Held() => View(await review.GetHeldAsync());

    // one action for both answers: the choice is a value in the form, never the button that happened to be pressed
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Decide(long transactionId, string? decision, string? reason, long? nextId = null)
    {
        var approve = decision == "approve";
        var error = decision switch
        {
            "approve" => await review.ApproveAsync(transactionId, StaffId, StaffRole, reason),
            "reject" => await review.RejectAsync(transactionId, StaffId, StaffRole, reason),
            _ => "Choose Approve or Reject.",
        };

        TempData["Message"] = error ?? (approve ? "Transfer approved." : "Transfer rejected. The sender was refunded.");
        if (error is not null)
        {
            KeepText("Reason", reason);
            return RedirectToAction("Decision", new { id = transactionId });   // nothing happened: stay here
        }
        if (nextId is null) return RedirectToAction("Held");

        TempData["Message"] += " This is the next one on hold.";
        return RedirectToAction("Decision", new { id = nextId });
    }

    // refused: show what they typed again. A text that is too long does not fit in the cookie behind TempData.
    private void KeepText(string key, string? text)
    {
        if (CaseNote.Clean(text) is string kept) TempData[key] = kept;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddNote(long transactionId, string? text, IFormFile? file)
    {
        string? error;
        if (file?.Length > CaseService.MaxFileBytes) error = CaseService.BadFile;   // before reading it into memory
        else
        {
            using var memory = new MemoryStream();
            if (file is not null) await file.CopyToAsync(memory);
            error = await cases.AddNoteAsync(transactionId, StaffId, text, file?.FileName, file is null ? null : memory.ToArray());
        }
        if (error is not null) KeepText("NoteText", text);
        TempData["Message"] = error ?? "Note added.";
        return RedirectToAction("Investigation", new { id = transactionId });
    }

    // with a file name it always downloads, so it can never run as a page of this site
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> CaseFile(long id)
    {
        Response.Headers.XContentTypeOptions = "nosniff";
        return await cases.GetFileAsync(id) is { } f ? File(f.Content, f.ContentType, f.FileName) : NotFound();
    }

    public Task<IActionResult> Investigation(long? id) => Case(id);

    // Investigation, Assessment and Decision show the same transfer; MVC picks the view by the action's name
    private async Task<IActionResult> Case(long? id)
    {
        if (id is null) return View("CaseList", await review.GetCaseListAsync(100));   // from the menu: choose a case first
        return await review.GetCaseAsync(id.Value) is { } transfer ? View(transfer) : NotFound();
    }

    //means anyone can open this action, even without logging in. It cancels [Authorize].
    [AllowAnonymous]
    public IActionResult Login() => View();

    public async Task<IActionResult> Management() => View(await customers.GetAsync());

    // everything about one customer
    public async Task<IActionResult> Customer(int id) => await overview.GetAsync(id) is { } customer ? View(customer) : NotFound();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCustomerActive(int customerId, bool active, bool backToCustomer = false)
    {
        TempData["Message"] = await customers.SetCustomerActiveAsync(customerId, active, StaffId, StaffRole)
            ?? (active ? "Customer reactivated." : "Customer suspended. They cannot log in, and an open session ends at the next page.");
        return backToCustomer ? RedirectToAction("Customer", new { id = customerId }) : RedirectToAction("Management");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Manager")]
    public async Task<IActionResult> SetDailyLimit(int customerId, decimal? limit, string? reason)
    {
        TempData["Message"] = await customers.SetDailyLimitAsync(customerId, limit, reason, StaffId) ?? $"Daily limit changed to {limit:C}.";
        return RedirectToAction("Customer", new { id = customerId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAccountActive(int accountId, bool active)
    {
        TempData["Message"] = await customers.SetAccountActiveAsync(accountId, active, StaffId, StaffRole)
            ?? (active ? "Account reactivated." : "Account suspended. It cannot send or receive money.");
        return RedirectToAction("Management");
    }

    // what visitors wrote in the contact form on the homepage
    public async Task<IActionResult> Messages() => View(await contact.GetAsync());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HandleMessage(long id)
    {
        TempData["Message"] = await contact.MarkHandledAsync(id, StaffId, StaffRole) ?? "Message marked as handled.";
        return RedirectToAction("Messages");
    }

    public async Task<IActionResult> NewCustomers() => View(await customers.GetApplicationsAsync());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveCustomer(int customerId)
    {
        TempData["Message"] = await customers.ApproveAsync(customerId, StaffId, StaffRole) ?? "Customer approved. They can log in now.";
        return RedirectToAction("NewCustomers");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectCustomer(int customerId, string? reason)
    {
        TempData["Message"] = await customers.RejectAsync(customerId, reason, StaffId, StaffRole) ?? "Customer rejected. They see the reason when they try to log in.";
        return RedirectToAction("NewCustomers");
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
            ?? "Rules saved. Score limits apply from the next transfer, manager limits at once.";
        return RedirectToAction("Rules");
    }

    // the logged-in staff member's own details
    public async Task<IActionResult> Settings() => View(await auth.GetBadgeAsync(StaffId));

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
