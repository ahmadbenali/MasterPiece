using System.ComponentModel.DataAnnotations;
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
        public Task<TransferLimitsDto?> GetLimitsAsync(int customerId) => throw new NotSupportedException();
        public Task<List<TransactionDto>> GetHeldAsync(int customerId) => throw new NotSupportedException();
        public Task<List<AccountDto>> GetAccountsAsync(int customerId) => Task.FromResult(new List<AccountDto>());
        public Task<List<TransactionDto>> GetHistoryAsync(int customerId, int count = 50) => Task.FromResult(new List<TransactionDto>());
        public Task<HistoryPageDto> GetHistoryPageAsync(int customerId, HistoryFilterDto filter) =>
            Task.FromResult(new HistoryPageDto(null, [], 0, 1, 1, filter, []));
        public Task<TransferPageDto> GetTransferPageAsync(int customerId, TransferDto? form = null) =>
            Task.FromResult(new TransferPageDto(null, form ?? new TransferDto(), [], [], [], []));
        public Task SetFavoriteAsync(int customerId, string? destination, bool favorite) => Task.CompletedTask;
        public bool Sent { get; private set; }
        public Task<SendResult> SendAsync(int customerId, TransferDto dto, int? moneyRequestId = null)
        {
            Sent = true;
            return Task.FromResult(result);
        }
    }

    private class FakePins(string? error) : IPinService
    {
        public Task<bool> HasPinAsync(int customerId) => Task.FromResult(true);
        public Task CreateAsync(int customerId, string pin) => Task.CompletedTask;
        public Task<string?> ChangeAsync(int customerId, ChangePinDto dto) => Task.FromResult<string?>(null);
        public Task<string?> CheckAsync(int customerId, string? pin) => Task.FromResult(error);
    }

    private class NoTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private static CustomerController Make(SendResult result) => Make(new FakeTransfers(result), null);

    private static CustomerController Make(FakeTransfers transfers, string? pinError)
    {
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "1")], "test")),
        };
        return new CustomerController(transfers, null!, null!, null!, null!, null!, null!, null!, null!, new FakePins(pinError), null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new NoTempData()),
        };
    }

    private static TransferDto Form() => new() { Recipient = " Sam ", Amount = 25m };

    [Fact]
    public async Task Wrong_pin_never_reaches_the_transfer()
    {
        var transfers = new FakeTransfers(new SendResult(SendOutcome.Sent));
        var controller = Make(transfers, "Wrong PIN.");

        Assert.IsType<ViewResult>(await controller.Transfer(Form(), "0000"));

        Assert.False(transfers.Sent);
        Assert.Equal("Wrong PIN.", controller.ViewBag.Error);
    }

    [Fact]
    public async Task Held_transfer_says_under_review()
    {
        var controller = Make(new SendResult(SendOutcome.Held));

        var result = await controller.Transfer(Form(), "1234");

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Transfer under review", controller.TempData["Title"]);
        Assert.Contains("under review", (string)controller.TempData["Message"]!);
    }

    [Fact]
    public async Task Sent_transfer_says_sent()
    {
        var controller = Make(new SendResult(SendOutcome.Sent));

        await controller.Transfer(Form(), "1234");

        Assert.Equal("Transfer sent", controller.TempData["Title"]);
        Assert.Contains("sent to Sam", (string)controller.TempData["Message"]!);
    }

    [Fact]
    public async Task Refused_transfer_shows_the_reason_and_keeps_the_form()
    {
        var controller = Make(new SendResult(SendOutcome.Refused, "Not enough money, or your account is not active."));

        var result = await controller.Transfer(Form(), "1234");

        Assert.IsType<ViewResult>(result);
        Assert.Equal("Not enough money, or your account is not active.", controller.ViewBag.Error);
        Assert.False(controller.TempData.ContainsKey("Title"));
    }

    [Theory]
    [InlineData("JO94 CBJO 0010 0000 0000 0131 0003 02", true)]   // 30 letters and digits, 37 characters with the spaces
    [InlineData("nb 00000001-01", true)]
    [InlineData("1111 1111 1111 1111 1111 1111 1111 1111 111", false)]   // 35 digits
    [InlineData("1 2 3 4 5", false)]
    [InlineData("AB_12345", false)]
    public void Spaces_do_not_count_in_an_account_number(string destination, bool valid)
    {
        var context = new ValidationContext(new TransferDto()) { MemberName = nameof(TransferDto.Destination) };
        Assert.Equal(valid, Validator.TryValidateProperty(destination, context, null));
    }
}
