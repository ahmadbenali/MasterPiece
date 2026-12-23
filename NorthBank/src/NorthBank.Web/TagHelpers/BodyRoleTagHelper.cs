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
    }
}