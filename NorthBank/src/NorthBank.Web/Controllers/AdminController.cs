using Microsoft.AspNetCore.Mvc;

namespace NorthBank.Web.Controllers;

public class AdminController : Controller
{
    public IActionResult Index() => View();

    public IActionResult Assessment() => View();

    public IActionResult Assessment2048() => View();

    public IActionResult CaseSaved() => View();

    public IActionResult CaseSaved2048() => View();

    public IActionResult Cases() => View();

    public IActionResult Confirmations() => View();

    public IActionResult Credentials() => View();

    public IActionResult Decision() => View();

    public IActionResult Decision2048() => View();

    public IActionResult Exit() => View();

    public IActionResult Flagged() => View();

    public IActionResult Investigation() => View();

    public IActionResult Investigation2048() => View();

    public IActionResult Login() => View();

    public IActionResult Management() => View();

    public IActionResult Reports() => View();

    public IActionResult Rules() => View();

    public IActionResult Settings() => View();

    public IActionResult Stream() => View();
}
