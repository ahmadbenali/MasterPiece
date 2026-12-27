using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NorthBank.Web.DTOs;
using NorthBank.Web.Services;
using System.Security.Claims;

namespace NorthBank.Web.Controllers;

public class AccountController(IAuthService authService) : Controller
{
    public IActionResult CustomerLogin() => View();

    [HttpGet]
    public IActionResult Login() => User.Identity?.IsAuthenticated == true ? AccessDenied() : View();   // already logged in: go home

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginDto dto)
    {
        // 1. is the form valid, and are the email and password correct?
        var login = ModelState.IsValid ? await authService.LoginAsync(dto, Request.DeviceName()) : new LoginResult(null);
        if (login.User is not { } user)
        {
            ViewBag.Error = login.Message ?? "Wrong email or password. " +
                $"After {AuthService.MaxFailedTries} wrong tries, wait {AuthService.LockMinutes} minutes.";
            return View();
        }

        // 2. create the cookie
        await EndCurrentSessionAsync();
        await HttpContext.SignInUserAsync(user, dto.Remember);


        // 4. send the user where they wanted to go, or to their home page
        if (Url.IsLocalUrl(dto.ReturnUrl)) return LocalRedirect(dto.ReturnUrl);

        return RedirectToAction("Index", user.Role);   // role name = controller name
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterDto dto)
    {
        var error = ModelState.IsValid
            ? await authService.RegisterAsync(dto)
            : ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage;
        if (error is not null)
        {
            ViewBag.Error = error;
            ViewBag.StartMode = "signup";   // reopen the page on the sign-up tab
            ViewBag.Form = dto;   // keep what they typed, except the password
            return View("Login");
        }
        return RedirectToAction("Submitted");   // not logged in: staff must approve the customer first
    }

    public IActionResult Submitted() => View();

    public IActionResult AccessDenied() =>
        RedirectToAction("Index", User.FindFirstValue(ClaimTypes.Role) ?? "Home");

    // a link on another site sends GET with the user's cookie, so GET must not log anyone out: it goes to the user's home page
    [HttpGet]
    public IActionResult Logout() => AccessDenied();

    // [Authorize] runs before the token check: with an ended session the user sees the login page, not an error
    [HttpPost, ActionName("Logout")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LogoutPost()
    {
        await EndCurrentSessionAsync();
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("LoggedOut");   // a refresh repeats this page, not the POST
    }

    public IActionResult LoggedOut() => User.Identity?.IsAuthenticated == true ? AccessDenied() : View("Logout");

    // the login of the cookie this browser sends now, if any: a new cookie replaces it, so nobody can use the old one
    private async Task EndCurrentSessionAsync()
    {
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) is { } id) await authService.EndSessionAsync(int.Parse(id), User.SessionId());
    }

    public IActionResult Verification() => View();
}