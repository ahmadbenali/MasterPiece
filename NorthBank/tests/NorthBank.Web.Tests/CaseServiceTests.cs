using System.Reflection;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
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
            Assert.Null(await new FraudReviewService(db).RejectAsync(id, sara, "Admin", "Checked"));
        var after = await Page();
        Assert.Empty(after.Open);
        Assert.Equal(1, after.ClosedToday);
        var closed = Assert.Single(after.Closed);
        Assert.Equal((id, "Blocked", "Test Person"), (closed.TransactionId, closed.Status, closed.DecidedBy));
        Assert.NotNull(await Take(open.CaseId, ali));                           // closed cases cannot be taken
        Assert.NotNull(await Release(open.CaseId, sara, isManager: true));
    }

    private async Task<string?> Decide(long id, int staffId, string role)
    {
        await using var db = fixture.NewContext();
        return await new FraudReviewService(db).ApproveAsync(id, staffId, role, "Checked");
    }

    private async Task<int> Agent(string role = "Admin", string status = "Active")
    {
        var id = (await fixture.SeedCustomerAsync()).CustomerId;
        await using var db = fixture.NewContext();
        await db.Users.Where(u => u.UserId == id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, role).SetProperty(u => u.Status, status));
        return id;
    }

    private async Task<long> CaseOf(long id)
    {
        await using var db = fixture.NewContext();
        return await db.FraudAlerts.Where(a => a.TransactionId == id).Select(a => a.AlertId).SingleAsync();
    }

    private async Task<string?> Assign(long caseId, int agentId, int managerId = 0)
    {
        await using var db = fixture.NewContext();
        return await new CaseService(db).AssignAsync(caseId, agentId, managerId);
    }

    private async Task<string> StatusOf(long id)
    {
        await using var db = fixture.NewContext();
        return await db.Transactions.Where(t => t.TransactionId == id).Select(t => t.Status).SingleAsync();
    }

    // these two run on their own database, because the test above counts every case
    public class Rules(DbFixture fixture) : IClassFixture<DbFixture>
    {
        private readonly CaseServiceTests cases = new(fixture);

        [Fact]
        public async Task Only_the_owner_or_a_manager_can_decide_and_a_manager_can_move_a_case()
        {
            var (ali, sara, manager) = (await cases.Agent(), await cases.Agent(), await cases.Agent("Manager"));
            var id = await cases.Send(2000m);
            var caseId = await cases.CaseOf(id);

            Assert.Contains("Take this case", await cases.Decide(id, ali, "Admin"));       // nobody has it
            Assert.Null(await cases.Assign(caseId, ali));
            Assert.Contains("Somebody else", await cases.Decide(id, sara, "Admin"));
            Assert.Equal("OnHold", await cases.StatusOf(id));                               // a refused decision changes nothing

            Assert.NotNull(await cases.Assign(caseId, ali));                                // Ali already has it
            Assert.NotNull(await cases.Assign(caseId, manager));                            // only agents
            Assert.NotNull(await cases.Assign(caseId, await cases.Agent(status: "Suspended")));
            Assert.NotNull(await cases.Assign(caseId, await cases.Agent("Customer")));

            Assert.Null(await cases.Assign(caseId, sara));                                  // moved
            Assert.Contains("Somebody else", await cases.Decide(id, ali, "Admin"));
            await using (var db = fixture.NewContext())                                     // a message to each new owner and to the old one, none for the refused ones
            {
                var messages = await db.Notifications.Where(n => n.Message.Contains($"case #{caseId},")).ToListAsync();
                Assert.Equal(3, messages.Count);
                Assert.All(messages, n => Assert.Equal($"/admin/investigation/{id}", n.Link));
                Assert.Single(messages, n => n.UserId == ali && n.Message.Contains("gave you"));
                Assert.Single(messages, n => n.UserId == sara && n.Message.Contains("gave you"));
                Assert.Single(messages, n => n.UserId == ali && n.Message.Contains("moved your") && n.Message.EndsWith("to Test Person."));
            }
            Assert.Null(await cases.Decide(id, sara, "Admin"));
            Assert.Equal("Completed", await cases.StatusOf(id));
            Assert.NotNull(await cases.Assign(caseId, ali));                                // closed

            var other = await cases.Send(2000m);
            Assert.Null(await cases.Assign(await cases.CaseOf(other), ali));
            Assert.Null(await cases.Decide(other, manager, "Manager"));                     // a manager decides any case

            var own = await cases.CaseOf(await cases.Send(2000m));
            Assert.Null(await cases.Take(own, manager));
            Assert.Null(await cases.Assign(own, ali, manager));                             // no message to the manager about their own click
            await using (var db = fixture.NewContext())
                Assert.False(await db.Notifications.AnyAsync(n => n.UserId == manager));
        }

        [Theory]
        [InlineData(2250, null)]     // very large
        [InlineData(2000, 0.90)]     // critical
        public async Task The_biggest_risks_need_a_manager(int amount, double? score)
        {
            var (ali, manager) = (await cases.Agent(), await cases.Agent("Manager"));
            var id = await cases.Send(amount);
            await using (var db = fixture.NewContext())
                if (score is double s) await db.FraudAlerts.Where(a => a.TransactionId == id).ExecuteUpdateAsync(x => x.SetProperty(a => a.CombinedRiskScore, (decimal)s));
            Assert.Null(await cases.Take(await cases.CaseOf(id), ali));                     // an agent can still check it

            Assert.Contains("Only a manager", await cases.Decide(id, ali, "Admin"));
            Assert.Equal("OnHold", await cases.StatusOf(id));
            await using (var db = fixture.NewContext())
                Assert.True((await new FraudReviewService(db).GetCaseAsync(id))!.NeedsManager);

            Assert.Null(await cases.Decide(id, manager, "Manager"));
        }
    }

    [Fact]
    public void Only_a_manager_can_assign() =>
        Assert.Equal("Manager", typeof(AdminController).GetMethod(nameof(AdminController.AssignCase))!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);

    [Theory]
    [InlineData(nameof(AdminController.AssignCase))]
    [InlineData(nameof(AdminController.TakeCase))]
    [InlineData(nameof(AdminController.ReleaseCase))]
    public void Changes_are_POST_only_and_need_the_antiforgery_token(string action)
    {
        var method = typeof(AdminController).GetMethod(action)!;
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
