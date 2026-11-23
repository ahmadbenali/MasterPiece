using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace NorthBank.Web.Controllers;


//"only logged-in users can open these pages".
[Authorize]
public class CustomerController : Controller
{
    public IActionResult Index() => View();

    public IActionResult Accounts() => View();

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
