using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.DependencyInjection;
using NorthBank.Web.Controllers;
using NorthBank.Web.TagHelpers;

namespace NorthBank.Web.Tests;

public class LogoutTests
{
    [Fact]
    public void Only_a_protected_post_ends_the_session()
    {
        var post = typeof(AccountController).GetMethod(nameof(AccountController.LogoutPost))!;
        Assert.NotNull(post.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(post.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        Assert.NotNull(post.GetCustomAttribute<AuthorizeAttribute>());

        // no auth service here: a GET that tried to end the session would crash
        var controller = new AccountController(null!) { ControllerContext = new() { HttpContext = Http("Customer") } };
        var result = Assert.IsType<RedirectToActionResult>(controller.Logout());
        Assert.Equal(("Index", "Customer"), (result.ActionName, result.ControllerName));

        // "You are logged out" is only for someone who is
        Assert.IsType<RedirectToActionResult>(controller.LoggedOut());
        controller.ControllerContext.HttpContext = Http(null);
        Assert.IsType<ViewResult>(controller.LoggedOut());
    }

    [Theory]
    [InlineData("Customer")]
    [InlineData("Admin")]
    [InlineData("Manager")]
    [InlineData(null)]
    public void The_public_home_and_login_pages_are_only_for_visitors(string? role)
    {
        var context = new ControllerContext { HttpContext = Http(role) };
        IActionResult[] results = [new HomeController(null!) { ControllerContext = context }.Index(), new AccountController(null!) { ControllerContext = context }.Login()];

        Assert.All(results, result =>
        {
            if (role is null) Assert.IsType<ViewResult>(result);
            else Assert.Equal(role, Assert.IsType<RedirectToActionResult>(result).ControllerName);
        });
    }

    [Theory]
    [InlineData("Customer", true)]
    [InlineData(null, false)]
    public void Every_logged_in_page_gets_the_logout_form(string? role, bool expected)
    {
        var services = new ServiceCollection().AddLogging().AddAntiforgery().BuildServiceProvider();
        var http = Http(role);
        http.RequestServices = services;
        var helper = new BodyRoleTagHelper(services.GetRequiredService<IAntiforgery>()) { ViewContext = new ViewContext { HttpContext = http } };
        var output = new TagHelperOutput("body", [], (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

        helper.Process(new TagHelperContext([], new Dictionary<object, object>(), "1"), output);

        var html = output.PostContent.GetContent(HtmlEncoder.Default);
        Assert.Equal(expected, html.Contains("action=\"/account/logout\"") && html.Contains("__RequestVerificationToken"));
    }

    private static DefaultHttpContext Http(string? role) => new()
    {
        User = new ClaimsPrincipal(role is null ? new ClaimsIdentity()
            : new ClaimsIdentity([new(ClaimTypes.NameIdentifier, "1"), new(ClaimTypes.Role, role)], "test")),
    };
}
