using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NorthBank.Web.Data;
using NorthBank.Web.Models;
using System.Security.Claims;

namespace NorthBank.Web.Controllers;

public class AccountController (NorthBankDbContext db) : Controller
{
    public IActionResult CustomerLogin() => View();

    [HttpGet]
    public IActionResult Login() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string email, string password, bool remember, string? returnUrl)
    {
        // 1. find the user and check the password
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user is null || user.Status != "Active" ||
            new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, password)
                == PasswordVerificationResult.Failed)
        {
            ViewBag.Error = "Wrong email or password.";
            return View();
        }

        // 2. the facts we put inside the cookie
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
        };
        
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        // 3. create the cookie
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = remember });

        user.LastLoginAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        // 4. send the user where they wanted to go, or to their home page
        if (Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);

        return user.Role == "Customer"
            ? RedirectToAction("Index", "Customer")
            : RedirectToAction("Index", "Admin");   // Admin + Manager, same as your signin.js did
    }


    public IActionResult Logout() => View();

    public IActionResult Verification() => View();
}
