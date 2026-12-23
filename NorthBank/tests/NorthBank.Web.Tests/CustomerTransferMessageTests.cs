using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class CustomerTransferMessageTests
{
    private class FakeTransfers(SendResult result) : ITransferService
    {
        public Task<List<AccountDto>> GetAccountsAsync(int customerId) => Task.FromResult(new List<AccountDto>());
        public Task<List<TransactionDto>> GetHistoryAsync(int customerId, int count = 50) => Task.FromResult(new List<TransactionDto>());
        public Task<HistoryPageDto> GetHistoryPageAsync(int customerId, HistoryFilterDto filter) =>
            Task.FromResult(new HistoryPageDto(null, [], 0, 1, 1, filter, []));
        public Task<TransferPageDto> GetTransferPageAsync(int customerId, TransferDto? form = null) =>
            Task.FromResult(new TransferPageDto(null, form ?? new TransferDto(), [], [], []));
        public Task<SendResult> SendAsync(int customerId, TransferDto dto) => Task.FromResult(result);
    }

    private class NoTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private static CustomerController Make(SendResult result)
    {
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "1")], "test")),
        };
        return new CustomerController(new FakeTransfers(result), null!, null!, null!, null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new NoTempData()),
        };
    }

    private static TransferDto Form() => new() { Recipient = " Sam ", Amount = 25m };

    [Fact]
    public async Task Held_transfer_says_under_review()
    {
        var controller = Make(new SendResult(SendOutcome.Held));

        var result = await controller.Transfer(Form());

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Transfer under review", controller.TempData["Title"]);
        Assert.Contains("under review", (string)controller.TempData["Message"]!);
    }

    [Fact]
    public async Task Sent_transfer_says_sent()
    {
        var controller = Make(new SendResult(SendOutcome.Sent));

        await controller.Transfer(Form());

        Assert.Equal("Transfer sent", controller.TempData["Title"]);
        Assert.Contains("sent to Sam", (string)controller.TempData["Message"]!);
    }

    [Fact]
    public async Task Refused_transfer_shows_the_reason_and_keeps_the_form()
    {
        var controller = Make(new SendResult(SendOutcome.Refused, "Not enough money, or your account is not active."));

        var result = await controller.Transfer(Form());

        Assert.IsType<ViewResult>(result);
        Assert.Equal("Not enough money, or your account is not active.", controller.ViewBag.Error);
        Assert.False(controller.TempData.ContainsKey("Title"));
    }
}
