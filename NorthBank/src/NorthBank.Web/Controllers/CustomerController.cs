using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using NorthBank.Web.DTOs;
using NorthBank.Web.Services;
using System.Security.Claims;

namespace NorthBank.Web.Controllers;


//"only logged-in users can open these pages".
[Authorize(Roles ="Customer")]
public class CustomerController(ITransferService transfers, IConfirmationService confirmations, ISpendingService spending,
    ISubscriptionService subscriptions, IAuthService auth, ISecurityService security, ICardService cards, IAtmService atms,
    INotificationService notifications, IPinService pins, IMoneyRequestService requests, IPotService pots) : Controller
{
    // who is logged in: from the cookie, never from the form
    private int CustomerId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // runs before every action here: a customer without a PIN can only create one
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var creating = context.ActionDescriptor.RouteValues["action"] == nameof(CreatePin);
        var hasPin = await pins.HasPinAsync(CustomerId);
        if (hasPin == creating)   // no PIN yet, or a PIN exists and there is nothing to create
            context.Result = RedirectToAction(hasPin ? nameof(Index) : nameof(CreatePin));
        else
            await next();
    }

    public IActionResult CreatePin() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreatePin(CreatePinDto dto)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Error = FirstError();
            return View();
        }
        await pins.CreateAsync(CustomerId, dto.Pin);
        return RedirectToAction("Index");
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.History = await transfers.GetHistoryAsync(CustomerId, 3);   // "Recent activity"
        ViewBag.Card = await cards.GetAsync(CustomerId);
        return View(await transfers.GetAccountsAsync(CustomerId));
    }

    public async Task<IActionResult> Accounts() => View(await transfers.GetAccountsAsync(CustomerId));

    public async Task<IActionResult> Atm() => View(await atms.GetAsync(DateTime.UtcNow));

    // the card lives on the Overview page
    public IActionResult Cards() => RedirectToAction("Index", "Customer", null, "cards");

    // the popup calls these two; error = null means it worked
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> FreezeCard() => Json(new { error = await cards.FreezeAsync(CustomerId) });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UnfreezeCard(string? currentPassword) =>
        Json(new { error = await cards.UnfreezeAsync(CustomerId, currentPassword) });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCardSettings(CardSettingsFormDto dto)
    {
        TempData["Card"] = (ModelState.IsValid ? await cards.SaveSettingsAsync(CustomerId, dto) : FirstError()) ?? "Your card settings were saved.";
        return Cards();
    }

    // "Was this you?": the customer's held transfers that still need an answer
    public async Task<IActionResult> FraudConfirmation() => View(await confirmations.GetPendingAsync(CustomerId));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AnswerTransfer(long transactionId, bool recognized)
    {
        TempData["Answer"] = await confirmations.AnswerAsync(CustomerId, transactionId, recognized)
            ?? (recognized ? "Thank you. Our team will finish the check." : "Thank you for telling us. The money stays on hold while our team checks this transfer.");
        return RedirectToAction("FraudConfirmation");
    }

    public async Task<IActionResult> History(HistoryFilterDto filter) => View(await transfers.GetHistoryPageAsync(CustomerId, filter));

    // the customer says what a payment was for, then returns to the same History page
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCategory(long transactionId, int? categoryId, HistoryFilterDto filter)
    {
        TempData["History"] = (ModelState.IsValid ? await spending.SetCategoryAsync(CustomerId, transactionId, categoryId) : "Choose a category from the list.")
            ?? "Category saved.";
        return RedirectToAction("History", new { filter.Direction, filter.Search, filter.PageNumber });
    }

    // opening the page marks everything as read
    public async Task<IActionResult> Notifications() => View(await notifications.OpenAsync(CustomerId));

    public async Task<IActionResult> Insights() => View(await spending.GetInsightsAsync(CustomerId));

    public async Task<IActionResult> Profile() => View(await auth.GetCustomerProfileAsync(CustomerId));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProfile(CustomerProfileFormDto dto)
    {
        if (!ModelState.IsValid) return ProfileMessage(FirstError());
        await auth.UpdateCustomerProfileAsync(CustomerId, dto);
        return ProfileMessage("Your profile was saved.");
    }

    // only the customer's own photo: there is no id in the address
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Photo()
    {
        Response.Headers.XContentTypeOptions = "nosniff";   // the browser must treat it as a picture, never as a page
        return await auth.GetPhotoAsync(CustomerId) is { } png ? File(png, "image/png") : NotFound();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(AuthService.MaxPhotoBytes + 64 * 1024)]   // the photo and the rest of the form
    public async Task<IActionResult> SavePhoto(IFormFile? photo)
    {
        if (photo is null) return ProfileMessage("Choose a photo first.");
        using var memory = new MemoryStream();
        await photo.CopyToAsync(memory);
        return ProfileMessage(await auth.SavePhotoAsync(CustomerId, memory.ToArray()) ?? "Your photo was saved.");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemovePhoto()
    {
        await auth.RemovePhotoAsync(CustomerId);
        return ProfileMessage("Your photo was removed.");
    }

    // the popup calls this; error = null means it worked
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordDto dto) =>
        Json(new { error = ModelState.IsValid ? await auth.ChangePasswordAsync(CustomerId, dto, User.SessionId()) : FirstError() });

    private string FirstError() => ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage;

    private RedirectToActionResult ProfileMessage(string message)
    {
        TempData["Profile"] = message;
        return RedirectToAction("Profile");
    }

    public async Task<IActionResult> Security() => View(await security.GetAsync(CustomerId, User.SessionId()));

    // sessionId = that login; no id = every login except this one
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EndLogin(long? sessionId)
    {
        if (!ModelState.IsValid) return SecurityMessage("This login was not found.");
        if (sessionId is long id) await auth.EndSessionAsync(CustomerId, id);
        else await auth.EndOtherSessionsAsync(CustomerId, User.SessionId());
        return SecurityMessage(sessionId is null ? "All other devices are logged out." : "That device is logged out.");
    }

    // device-alerts.js asks this every 10 seconds; Program.cs does not count it as activity
    public const string OtherLoginPath = "/customer/otherlogin";

    [ResponseCache(NoStore = true)]
    public async Task<IActionResult> OtherLogin() =>
        await security.GetOtherLoginAsync(CustomerId, User.SessionId()) is { } login
            ? Json(new { login.SessionId, device = login.DeviceName ?? "Unknown device", at = login.StartedAt.ToString("d MMM, HH:mm") + " UTC" })
            : NoContent();

    // mine is nullable, so a missing answer is refused and never means "log it out"
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AnswerLogin(long sessionId, bool? mine)
    {
        if (!ModelState.IsValid || mine is not bool answer) return BadRequest();
        await security.AnswerLoginAsync(CustomerId, User.SessionId(), sessionId, answer);
        return NoContent();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetLimits(TransferLimitsFormDto dto) =>
        Json(new { error = ModelState.IsValid ? await security.SetLimitsAsync(CustomerId, dto) : FirstError() });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePin(ChangePinDto dto) =>
        Json(new { error = ModelState.IsValid ? await pins.ChangeAsync(CustomerId, dto) : FirstError() });

    // the first step of the PIN and limits popups; the change itself checks the password again. error = null means it worked
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckPassword(string currentPassword) =>
        Json(new { error = ModelState.IsValid ? await auth.CheckPasswordAsync(CustomerId, currentPassword) : FirstError() });

    private RedirectToActionResult SecurityMessage(string message)
    {
        TempData["Security"] = message;
        return RedirectToAction("Security");
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    public async Task<IActionResult> Subscriptions() => View(await subscriptions.GetAsync(CustomerId, Today));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Subscribe(int planId, DateOnly firstPayment) =>
        SubscriptionMessage(await subscriptions.SubscribeAsync(CustomerId, planId, firstPayment, Today),
            $"Subscribed. The first payment is on {firstPayment:d MMM yyyy}.");

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetSubscriptionActive(int subscriptionId, bool active) =>
        SubscriptionMessage(await subscriptions.SetActiveAsync(CustomerId, subscriptionId, active, Today),
            active ? "Payments are on again." : "Payments are paused. Nothing is paid until you turn them on.");

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelSubscription(int subscriptionId) =>
        SubscriptionMessage(await subscriptions.CancelAsync(CustomerId, subscriptionId), "Subscription cancelled. Nothing more is paid.");

    private RedirectToActionResult SubscriptionMessage(string? error, string success)
    {
        TempData["Subscriptions"] = error ?? success;
        return RedirectToAction("Subscriptions");
    }

    [HttpGet]
    public async Task<IActionResult> Transfer() => View(await transfers.GetTransferPageAsync(CustomerId));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Transfer(TransferDto dto, string? pin)
    {
        // the PIN is not in TransferDto: that form is shown again after a refusal, and subscriptions use it without a PIN
        var error = ModelState.IsValid ? await pins.CheckAsync(CustomerId, pin) : FirstError();
        var result = error is null
            ? await transfers.SendAsync(CustomerId, dto)
            : new SendResult(SendOutcome.Refused, error);

        if (result.Outcome != SendOutcome.Refused)
        {
            // Post/Redirect/Get: a page refresh shows the page again instead of sending again
            TempData["Title"] = result.Outcome == SendOutcome.Held ? "Transfer under review" : "Transfer sent";
            TempData["Message"] = result.Outcome == SendOutcome.Held
                ? $"{dto.Amount:C} to {dto.Recipient.Trim()} is under review. It will be sent after a check."
                : $"{dto.Amount:C} sent to {dto.Recipient.Trim()}.";
            return RedirectToAction("Transfer");
        }

        ViewBag.Error = result.Error;
        return View(await transfers.GetTransferPageAsync(CustomerId, dto));   // keep what they typed
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetFavorite(string? destination, bool favorite)
    {
        await transfers.SetFavoriteAsync(CustomerId, destination, favorite);
        return RedirectToAction("Transfer");
    }

    // "Request money": ask another customer, and answer what others ask
    [HttpGet]
    public async Task<IActionResult> Requests() => View(await requests.GetPageAsync(CustomerId));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Requests(MoneyRequestFormDto dto)
    {
        var error = ModelState.IsValid ? await requests.CreateAsync(CustomerId, dto) : FirstError();
        if (error is null) return RequestsMessage(null, $"You asked for {dto.Amount:C}. We tell you when they answer.");
        ViewBag.Error = error;
        return View(await requests.GetPageAsync(CustomerId, dto));   // keep what they typed
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AcceptRequest(int requestId, string? pin)
    {
        var result = await requests.AcceptAsync(CustomerId, requestId, pin);
        return RequestsMessage(result.Error, result.Outcome == SendOutcome.Held
            ? "Your payment is under review. It will be sent after a check." : "The request is paid.");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeclineRequest(int requestId) =>
        RequestsMessage(await requests.DeclineAsync(CustomerId, requestId), "Request declined. No money was sent.");

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelRequest(int requestId) =>
        RequestsMessage(await requests.CancelAsync(CustomerId, requestId), "Request cancelled.");

    private RedirectToActionResult RequestsMessage(string? error, string success)
    {
        TempData[error is null ? "Requests" : "RequestsError"] = error ?? success;
        return RedirectToAction("Requests");
    }

    // "Savings pots": money put aside for a goal. No PIN, because the money stays the customer's own.
    [HttpGet]
    public async Task<IActionResult> Pots() => View(await pots.GetPageAsync(CustomerId));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pots(PotFormDto dto)
    {
        var error = ModelState.IsValid ? await pots.CreateAsync(CustomerId, dto) : FirstError();
        if (error is null) return PotsMessage(null, "Your pot is ready. Now move money in.");
        ViewBag.Error = error;
        return View(await pots.GetPageAsync(CustomerId, dto));   // keep what they typed
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MovePot(PotMoveDto dto) =>
        PotsMessage(ModelState.IsValid ? await pots.MoveAsync(CustomerId, dto) : FirstError(),
            dto.Direction == "in" ? $"{dto.Amount:C} moved into your pot." : $"{dto.Amount:C} moved back to your account.");

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePot(int potId) =>
        PotsMessage(await pots.DeleteAsync(CustomerId, potId), "Pot deleted. Any money in it is back in your account.");

    private RedirectToActionResult PotsMessage(string? error, string success)
    {
        TempData[error is null ? "Pots" : "PotsError"] = error ?? success;
        return RedirectToAction("Pots");
    }

    public IActionResult TransferReview() => View();

    public IActionResult TransferSuccess() => View();
}
