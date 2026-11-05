using Microsoft.AspNetCore.Mvc;

namespace NorthBank.Web.Controllers;

public class ManagerController : Controller
{
    public IActionResult Index() => View();
}
