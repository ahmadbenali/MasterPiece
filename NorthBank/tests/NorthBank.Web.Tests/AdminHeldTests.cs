using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class AdminHeldTests
{
    private class FakeReview(string? error = null) : IFraudReviewService
    {
        public List<string> Calls { get; } = [];
        public Task<List<HeldTransferDto>> GetHeldAsync() => Task.FromResult(new List<HeldTransferDto>());
        public Task<List<HeldTransferDto>> GetFlaggedAsync(int take) => Task.FromResult(new List<HeldTransferDto>());
        public Task<List<HeldTransferDto>> GetCaseListAsync(int take) => Task.FromResult(new List<HeldTransferDto>());
        public Task<TransferCaseDto?> GetCaseAsync(long id) => Task.FromResult<TransferCaseDto?>(null);
        public Task<ReportDto> GetReportAsync() => Task.FromResult(new ReportDto(0, 0, 0, 0, 0, [], [], []));
        public Task<OverviewDto> GetOverviewAsync() => Task.FromResult(new OverviewDto(new int[7], 0, 0, 0, 0, 0, 0, 0, null, null, []));
        public Task<MenuCountsDto> GetMenuCountsAsync() => Task.FromResult(new MenuCountsDto(0, 0, 0));
        public Task<List<StreamRowDto>> GetStreamAsync(int take) => Task.FromResult(new List<StreamRowDto>());
        public Task<string?> ApproveAsync(long id, int user, string role, string? reason) { Calls.Add($"approve {id} {user} {role} {reason}"); return Task.FromResult(error); }
        public Task<string?> RejectAsync(long id, int user, string role, string? reason) { Calls.Add($"reject {id} {user} {role} {reason}"); return Task.FromResult(error); }
    }

    private class NoTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private static T WithUser<T>(T controller, string id, string role) where T : Controller
    {
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Role, role)], "test")),
        };
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        controller.TempData = new TempDataDictionary(http, new NoTempData());
        return controller;
    }

    [Fact]
    public async Task Approve_uses_the_cookie_user_and_role_and_redirects_to_Held()
    {
        var review = new FakeReview();
        var controller = WithUser(new AdminController(review, null!, null!, null!, null!, null!, null!, null!, null!, null!), "7", "Manager");

        var result = await controller.Decide(55, "approve", "Checked");

        Assert.Equal(["approve 55 7 Manager Checked"], review.Calls);
        Assert.Equal("Held", Assert.IsType<RedirectToActionResult>(result).ActionName);
        Assert.Contains("approved", (string)controller.TempData["Message"]!);
    }

    [Theory]
    [InlineData(null, 56L)]                // done: the next one opens
    [InlineData("Already decided.", 55L)]  // nothing happened: the same one stays open
    public async Task Decision_page_opens_the_next_held_transfer(string? error, long opens)
    {
        var controller = WithUser(new AdminController(new FakeReview(error), null!, null!, null!, null!, null!, null!, null!, null!, null!), "7", "Manager");

        var result = Assert.IsType<RedirectToActionResult>(await controller.Decide(55, "approve", "Checked", nextId: 56));

        Assert.Equal("Decision", result.ActionName);
        Assert.Equal(opens, result.RouteValues!["id"]);
    }

    [Fact]
    public async Task Reject_shows_the_service_error_when_nothing_happened()
    {
        var review = new FakeReview("This transfer was already decided, or it was not found.");
        var controller = WithUser(new AdminController(review, null!, null!, null!, null!, null!, null!, null!, null!, null!), "3", "Admin");

        await controller.Decide(9, "reject", "Checked");

        Assert.Equal(["reject 9 3 Admin Checked"], review.Calls);
        Assert.Equal("This transfer was already decided, or it was not found.", controller.TempData["Message"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Approve transfer")]
    public async Task Without_a_clear_choice_nothing_is_decided(string? decision)
    {
        var review = new FakeReview();
        var controller = WithUser(new AdminController(review, null!, null!, null!, null!, null!, null!, null!, null!, null!), "7", "Manager");

        var result = Assert.IsType<RedirectToActionResult>(await controller.Decide(55, decision, "unknown person", nextId: 56));

        Assert.Empty(review.Calls);
        Assert.Equal(55L, result.RouteValues!["id"]);                       // the same case stays open
        Assert.Equal("unknown person", controller.TempData["Reason"]);      // with the typed reason
    }

    [Fact]
    public async Task The_case_pages_ask_for_a_case_first_and_know_when_it_does_not_exist()
    {
        var controller = WithUser(new AdminController(new FakeReview(), null!, null!, null!, null!, null!, null!, null!, null!, null!), "7", "Manager");
        foreach (var page in new[] { controller.Investigation, controller.Assessment, (Func<long?, Task<IActionResult>>)controller.Decision })
        {
            Assert.Equal("CaseList", Assert.IsType<ViewResult>(await page(null)).ViewName);
            Assert.IsType<NotFoundResult>(await page(99));
        }
    }

    [Fact]
    public void Decisions_are_POST_only_and_need_the_antiforgery_token()
    {
        var method = typeof(AdminController).GetMethod(nameof(AdminController.Decide))!;
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }

    [Fact]
    public void Held_pages_need_Admin_or_Manager_and_allow_nobody_anonymous()
    {
        Assert.Equal("Admin,Manager", typeof(AdminController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        foreach (var name in new[] { "Held", "Decide" })
            Assert.Null(typeof(AdminController).GetMethod(name)!.GetCustomAttribute<AllowAnonymousAttribute>());
    }
}
