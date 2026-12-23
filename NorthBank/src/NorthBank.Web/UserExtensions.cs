using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using NorthBank.Web.DTOs;

namespace NorthBank.Web;

public static class UserExtensions
{
    // "Test Admin" -> "TA", for the circle in the top bar
    public static string Initials(this ClaimsPrincipal user)
    {
        var words = (user.Identity?.Name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return "?";
        return (words.Length == 1 ? words[0][..1] : words[0][..1] + words[^1][..1]).ToUpperInvariant();
    }

    // which login this cookie belongs to; 0 = a cookie from before sessions were saved
    public static long SessionId(this ClaimsPrincipal user) => long.TryParse(user.FindFirstValue(ClaimTypes.Sid), out var id) ? id : 0;

    // "Chrome on Windows", from what the browser says about itself
    public static string DeviceName(this HttpRequest request)
    {
        var agent = request.Headers.UserAgent.ToString();
        string Find(params (string Text, string Name)[] known) => known.FirstOrDefault(k => agent.Contains(k.Text)).Name ?? "";
        // the order matters: Edge also says "Chrome", Chrome also says "Safari", an iPhone also says "Mac OS", Android also says "Linux"
        var browser = Find(("Edg", "Edge"), ("OPR/", "Opera"), ("Firefox/", "Firefox"), ("FxiOS", "Firefox"), ("Chrome/", "Chrome"), ("CriOS", "Chrome"), ("Safari/", "Safari"));
        var system = Find(("iPhone", "iPhone"), ("iPad", "iPad"), ("Android", "Android"), ("Windows", "Windows"), ("Mac OS", "Mac"), ("Linux", "Linux"));
        return $"{(browser == "" ? "Unknown browser" : browser)}{(system == "" ? "" : $" on {system}")}";
    }

    // writes the login cookie: at login, at sign-up, and again when staff change their own name or email
    public static Task SignInUserAsync(this HttpContext http, UserDto user, bool remember)
    {
        // the facts we put inside the cookie
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
            new(ClaimTypes.Sid, user.SessionId.ToString()),   // lets the bank end this login before the cookie expires
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        return http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = remember });
    }
}
