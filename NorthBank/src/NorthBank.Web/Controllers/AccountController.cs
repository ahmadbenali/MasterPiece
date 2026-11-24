using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using NorthBank.Web.DTOs;
using NorthBank.Web.Services;
using System.Security.Claims;

namespace NorthBank.Web.Controllers;

public class AccountController(IAuthService authService) : Controller
{
    public IActionResult CustomerLogin() => View();

    [HttpGet]
    public IActionResult Login() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginDto dto)
    {
        // 1. is the form valid, and are the email and password correct?
        var user = ModelState.IsValid ? await authService.LoginAsync(dto) : null;
        if (user is null)
        {
            ViewBag.Error = "Wrong email or password. " +
                $"After {AuthService.MaxFailedTries} wrong tries, wait {AuthService.LockMinutes} minutes.";
            return View();
        }

        // 2. create the cookie
        await SignInAsync(user, dto.Remember);


        // 4. send the user where they wanted to go, or to their home page
        if (Url.IsLocalUrl(dto.ReturnUrl)) return LocalRedirect(dto.ReturnUrl);

        return RedirectToAction("Index", user.Role);   // role name = controller name
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterDto dto)
    {
        var user = ModelState.IsValid ? await authService.RegisterAsync(dto) : null;
        if (user is null)
        {
            ViewBag.Error = ModelState.IsValid
                ? "This email already has an account. Log in instead."
                : ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage;
            ViewBag.StartMode = "signup";   // reopen the page on the sign-up tab
            return View("Login");
        }

        await SignInAsync(user, remember: false);
        return RedirectToAction("Index", "Customer");
    }

    // used by Login and Register
    private Task SignInAsync(UserDto user, bool remember)
    {
        // the facts we put inside the cookie
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        return HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = remember });
    }

    public IActionResult AccessDenied() =>
        RedirectToAction("Index", User.FindFirstValue(ClaimTypes.Role) ?? "Home");

    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return View();
    }

    public IActionResult Verification() => View();
}