using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace NorthBank.Web.Controllers;

[Authorize(Roles = "Manager")]
public class ManagerController : Controller
{
    public IActionResult Index() => View();
}
