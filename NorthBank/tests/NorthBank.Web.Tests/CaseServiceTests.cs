using System.Reflection;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class CaseServiceTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private async Task<long> Send(decimal amount)
    {
        var from = await fixture.SeedCustomerAsync(5000m);
        var to = await fixture.SeedCustomerAsync(0m);
        var reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
        await using var db = fixture.NewContext();
        await new TransferService(db).SendAsync(from.CustomerId, new TransferDto
        {
            Reference = reference, Recipient = "Some Person", Bank = "NorthBank", Destination = to.AccountNumber, Amount = amount,
        });
        return await db.Transactions.Where(t => t.TransactionRef == reference).Select(t => t.TransactionId).SingleAsync();
    }

    private async Task<CasesDto> Page()
    {
        await using var db = fixture.NewContext();
        return await new CaseService(db).GetAsync();
    }

    private async Task<string?> Take(long caseId, int staffId)
    {
        await using var db = fixture.NewContext();
        return await new CaseService(db).TakeAsync(caseId, staffId);
    }

    private async Task<string?> Release(long caseId, int staffId, bool isManager)
    {
        await using var db = fixture.NewContext();
        return await new CaseService(db).ReleaseAsync(caseId, staffId, isManager);
    }

    // one test, because the numbers count the whole database
    [Fact]
    public async Task Case_is_taken_by_one_person_released_and_closed_by_the_decision()
    {
        var ali = (await fixture.SeedCustomerAsync()).CustomerId;
        var sara = (await fixture.SeedCustomerAsync()).CustomerId;
        var id = await Send(2000m);
        await Send(10m);   // Low score: no case

        var open = Assert.Single((await Page()).Open);
        Assert.Equal((id, 2000m, (int?)null), (open.TransactionId, open.Amount, open.AssignedToId));

        Assert.Null(await Take(open.CaseId, ali));
        Assert.NotNull(await Take(open.CaseId, sara));                          // Ali already has it
        Assert.NotNull(await Release(open.CaseId, sara, isManager: false));     // not Sara's case
        Assert.Equal(ali, Assert.Single((await Page()).Open).AssignedToId);
        await using (var db = fixture.NewContext())
            Assert.Equal("Test Person", (await new FraudReviewService(db).GetCaseAsync(id))!.AssignedTo);

        Assert.Null(await Release(open.CaseId, sara, isManager: true));         // a manager can free any case
        Assert.Null(await Take(open.CaseId, sara));

        await using (var db = fixture.NewContext())
            Assert.Null(await new FraudReviewService(db).RejectAsync(id, ali, "Admin", "Checked"));
        var after = await Page();
        Assert.Empty(after.Open);
        Assert.Equal(1, after.ClosedToday);
        var closed = Assert.Single(after.Closed);
        Assert.Equal((id, "Blocked", "Test Person"), (closed.TransactionId, closed.Status, closed.DecidedBy));
        Assert.NotNull(await Take(open.CaseId, ali));                           // closed cases cannot be taken
        Assert.NotNull(await Release(open.CaseId, sara, isManager: true));
    }

    [Theory]
    [InlineData(nameof(AdminController.TakeCase))]
    [InlineData(nameof(AdminController.ReleaseCase))]
    public void Changes_are_POST_only_and_need_the_antiforgery_token(string action)
    {
        var method = typeof(AdminController).GetMethod(action)!;
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
