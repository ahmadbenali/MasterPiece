using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NorthBank.Web.DTOs;
using NorthBank.Web.Services;
using System.Security.Claims;

namespace NorthBank.Web.Controllers;


//"only logged-in users can open these pages".
[Authorize(Roles ="Customer")]
public class CustomerController(ITransferService transfers) : Controller
{
    // who is logged in: from the cookie, never from the form
    private int CustomerId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index()
    {
        ViewBag.History = await transfers.GetHistoryAsync(CustomerId, 3);   // "Recent activity"
        return View(await transfers.GetAccountsAsync(CustomerId));
    }

    public async Task<IActionResult> Accounts() => View(await transfers.GetAccountsAsync(CustomerId));

    public IActionResult Atm() => View();

    public IActionResult Cards() => View();

    public IActionResult FraudConfirmation() => View();

    public IActionResult History() => View();

    public IActionResult Insights() => View();

    public IActionResult Profile() => View();

    public IActionResult Security() => View();

    public IActionResult Subscriptions() => View();

    [HttpGet]
    public async Task<IActionResult> Transfer() => View(await transfers.GetTransferPageAsync(CustomerId));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Transfer(TransferDto dto)
    {
        var error = ModelState.IsValid
            ? await transfers.SendAsync(CustomerId, dto)
            : ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage;

        if (error is null)
        {
            // Post/Redirect/Get: a page refresh shows the page again instead of sending again
            TempData["Message"] = $"{dto.Amount:C} sent to {dto.Recipient.Trim()}.";
            return RedirectToAction("Transfer");
        }

        ViewBag.Error = error;
        return View(await transfers.GetTransferPageAsync(CustomerId, dto));   // keep what they typed
    }

    public IActionResult TransferReview() => View();

    public IActionResult TransferSuccess() => View();
}
