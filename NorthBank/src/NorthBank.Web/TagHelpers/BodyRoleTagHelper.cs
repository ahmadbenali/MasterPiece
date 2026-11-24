using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace NorthBank.Web.TagHelpers;

// adds data-role="Manager" to every <body>, so scripts can show the right menu links
[HtmlTargetElement("body")]
public class BodyRoleTagHelper : TagHelper
{
    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output) =>
        output.Attributes.SetAttribute("data-role", ViewContext.HttpContext.User.FindFirstValue(ClaimTypes.Role) ?? "");
}