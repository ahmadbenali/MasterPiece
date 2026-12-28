using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace NorthBank.Web.TagHelpers;

// adds data-role="Manager" to every <body>, so scripts can show the right menu links,
// and the logout form with its security token, so every logged-in page can log out by POST (workspace.js sends it)
[HtmlTargetElement("body")]
public class BodyRoleTagHelper(IAntiforgery antiforgery) : TagHelper
{
    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var http = ViewContext.HttpContext;
        output.Attributes.SetAttribute("data-role", http.User.FindFirstValue(ClaimTypes.Role) ?? "");
        if (http.User.Identity?.IsAuthenticated != true) return;

        output.PostContent.AppendHtml("<form id=\"logoutForm\" method=\"post\" action=\"/account/logout\" hidden>")
            .AppendHtml(antiforgery.GetHtml(http)).AppendHtml("</form>");

        output.PostContent.AppendHtml("<script src=\"/js/short-lists.js\" defer></script>");   // "Show more" under long lists

        // the Help panel, except while the customer must still create the PIN. The key separates the chats of two logins in one browser tab.
        if (http.Request.RouteValues["action"] as string == "CreatePin") return;
        output.Attributes.SetAttribute("data-help", $"{http.User.FindFirstValue(ClaimTypes.NameIdentifier)}-{http.User.SessionId()}");
        output.PostContent.AppendHtml("<link rel=\"stylesheet\" href=\"/css/help.css\"><script src=\"/js/help.js\" defer></script>")
            .AppendHtml("<script src=\"/js/notifications.js\" defer></script>");   // the number on the bell and its sound
        if (http.User.IsInRole("Customer")) output.PostContent.AppendHtml("<script src=\"/js/device-alerts.js\" defer></script>");   // "Is this you?"
    }
}