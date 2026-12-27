using System.Reflection;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class ConfirmationTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private async Task<(int CustomerId, long TransferId)> Send(decimal amount)
    {
        var from = await fixture.SeedCustomerAsync(5000m);
        var to = await fixture.SeedCustomerAsync(0m);
        var reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
        await using var db = fixture.NewContext();
        await new TransferService(db).SendAsync(from.CustomerId, new TransferDto
        {
            Reference = reference, Recipient = "Some Person", Bank = "NorthBank", Destination = to.AccountNumber, Amount = amount,
        });
        return (from.CustomerId, await db.Transactions.Where(t => t.TransactionRef == reference).Select(t => t.TransactionId).SingleAsync());
    }

    private async Task<string?> Answer(int customerId, long id, bool recognized)
    {
        await using var db = fixture.NewContext();
        return await new ConfirmationService(db).AnswerAsync(customerId, id, recognized);
    }

    private async Task<ConfirmationRowDto?> StaffRow(long id)
    {
        await using var db = fixture.NewContext();
        return (await new ConfirmationService(db).GetAllAsync(1000)).SingleOrDefault(r => r.TransactionId == id);
    }

    [Fact]
    public async Task Customer_answers_once_and_the_money_does_not_move()
    {
        var (customer, id) = await Send(2000m);
        await using (var db = fixture.NewContext())
            Assert.Equal(id, Assert.Single(await new ConfirmationService(db).GetPendingAsync(customer)).TransactionId);
        Assert.Null((await StaffRow(id))!.Response);   // staff see that it waits for an answer

        Assert.Null(await Answer(customer, id, recognized: false));
        Assert.NotNull(await Answer(customer, id, recognized: true));   // the first answer stays

        var row = (await StaffRow(id))!;
        Assert.Equal(("NotRecognized", "OnHold"), (row.Response, row.Status));
        Assert.NotNull(row.RespondedAt);
        await using var read = fixture.NewContext();
        Assert.Empty(await new ConfirmationService(read).GetPendingAsync(customer));
        Assert.Equal(3000m, await read.Accounts.Where(a => a.CustomerId == customer).Select(a => a.Balance).SingleAsync());
        Assert.Equal("NotRecognized", (await new FraudReviewService(read).GetCaseAsync(id))!.CustomerResponse);
    }

    [Fact]
    public async Task Only_the_owner_can_answer_and_only_while_the_transfer_is_on_hold()
    {
        var (owner, id) = await Send(2000m);
        var (stranger, small) = await Send(10m);   // Low score: never held

        Assert.NotNull(await Answer(stranger, id, recognized: true));
        Assert.NotNull(await Answer(stranger, small, recognized: true));
        Assert.Null(await StaffRow(small));

        await using (var db = fixture.NewContext())
            Assert.Null(await new FraudReviewService(db).RejectAsync(id, stranger, "Manager", "Checked"));
        Assert.NotNull(await Answer(owner, id, recognized: true));   // staff already decided
        Assert.Null((await StaffRow(id))!.Response);
    }

    [Fact]
    public async Task Database_allows_one_answer_per_transfer()
    {
        var (_, id) = await Send(2000m);
        await using var db = fixture.NewContext();
        db.CustomerConfirmations.Add(new CustomerConfirmation { TransactionId = id, Response = "Recognized" });
        db.CustomerConfirmations.Add(new CustomerConfirmation { TransactionId = id, Response = "NotRecognized" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public void Answer_is_POST_only_and_needs_the_antiforgery_token()
    {
        var method = typeof(CustomerController).GetMethod(nameof(CustomerController.AnswerTransfer))!;
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
