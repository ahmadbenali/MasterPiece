using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using NorthBank.Web.Models;

namespace NorthBank.Web.Controllers;

public class HomeController : Controller
{
    public IActionResult Index() => View();

    public IActionResult PoweredBy() => View();

    public IActionResult Welcome() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
