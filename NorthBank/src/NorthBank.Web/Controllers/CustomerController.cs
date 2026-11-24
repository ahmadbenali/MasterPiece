using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NorthBank.Web.Services;
using System.Security.Claims;

namespace NorthBank.Web.Controllers;


//"only logged-in users can open these pages".
[Authorize(Roles ="Customer")]
public class CustomerController(ITransferService transfers) : Controller
{
    // who is logged in: from the cookie, never from the form
    private int CustomerId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index() => View(await transfers.GetAccountsAsync(CustomerId));

    public async Task<IActionResult> Accounts() => View(await transfers.GetAccountsAsync(CustomerId));

    public IActionResult Atm() => View();

    public IActionResult Cards() => View();

    public IActionResult FraudConfirmation() => View();

    public IActionResult History() => View();

    public IActionResult Insights() => View();

    public IActionResult Profile() => View();

    public IActionResult Security() => View();

    public IActionResult Subscriptions() => View();

    public IActionResult Transfer() => View();

    public IActionResult TransferReview() => View();

    public IActionResult TransferSuccess() => View();
}
