using Microsoft.AspNetCore.Mvc;

namespace NorthBank.Web.Controllers;

public class AccountController : Controller
{
    public IActionResult CustomerLogin() => View();

    public IActionResult Login() => View();

    public IActionResult Logout() => View();

    public IActionResult Verification() => View();
}
