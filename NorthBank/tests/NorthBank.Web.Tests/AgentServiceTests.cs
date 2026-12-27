using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class AgentServiceTests(DbFixture fixture) : IClassFixture<DbFixture>
{
    private const string Password = "First@123456";
    private readonly PasswordHasher<User> hasher = new();

    private async Task<T> With<T>(Func<AgentService, Task<T>> work)
    {
        await using var db = fixture.NewContext();
        return await work(new AgentService(db, hasher));
    }

    private async Task<UserDto?> Login(string email)
    {
        await using var db = fixture.NewContext();
        return (await new AuthService(db, hasher).LoginAsync(new LoginDto { Email = email, Password = Password })).User;
    }

    private async Task<(int ManagerId, AgentRowDto Agent)> SeedAgent()
    {
        var manager = (await fixture.SeedCustomerAsync()).CustomerId;
        var email = $"{Guid.NewGuid():N}@test.local";
        Assert.Null(await With(a => a.AddAsync(new AddAgentDto { FullName = " New Agent ", Email = email, Password = Password }, manager)));
        return (manager, (await With(a => a.GetAsync())).Single(x => x.Email == email));
    }

    [Fact]
    public async Task Added_agent_can_log_in_as_admin_and_the_email_must_be_free()
    {
        var (manager, agent) = await SeedAgent();

        Assert.Equal(("New Agent", "Active"), (agent.FullName, agent.Status));
        Assert.Equal("Admin", (await Login(agent.Email))!.Role);
        Assert.NotNull(await With(a => a.AddAsync(new AddAgentDto { FullName = "Copy", Email = agent.Email, Password = Password }, manager)));
        await using var db = fixture.NewContext();
        Assert.Empty(await db.Users.Where(u => u.FullName == "Copy").ToListAsync());
    }

    [Fact]
    public async Task Suspended_agent_cannot_log_in_and_their_case_is_free_again()
    {
        var (manager, agent) = await SeedAgent();
        var sender = await fixture.SeedCustomerAsync();
        long alertId;
        await using (var db = fixture.NewContext())
        {
            var transfer = new Transaction { TransactionRef = $"T-{sender.AccountId}", AccountId = sender.AccountId, Direction = "Debit",
                TransactionType = "Transfer", Amount = 1m, Status = "OnHold", CreatedAt = DateTime.UtcNow };
            db.Transactions.Add(transfer);
            await db.SaveChangesAsync();
            var alert = new FraudAlert { TransactionId = transfer.TransactionId, RiskLevel = "High", AssignedTo = agent.UserId, FlaggedAt = DateTime.UtcNow };
            db.FraudAlerts.Add(alert);
            await db.SaveChangesAsync();
            alertId = alert.AlertId;
        }

        Assert.Null(await With(a => a.SetActiveAsync(agent.UserId, active: false, manager)));
        Assert.Null(await Login(agent.Email));
        await using (var db = fixture.NewContext())
            Assert.Null((await db.FraudAlerts.SingleAsync(x => x.AlertId == alertId)).AssignedTo);

        Assert.Null(await With(a => a.SetActiveAsync(agent.UserId, active: true, manager)));
        Assert.NotNull(await Login(agent.Email));
    }

    [Fact]
    public async Task Deleted_agent_leaves_the_list_but_the_record_and_the_log_stay()
    {
        var (manager, agent) = await SeedAgent();

        Assert.Null(await With(a => a.DeleteAsync(agent.UserId, manager)));

        Assert.Null(await Login(agent.Email));
        Assert.DoesNotContain(await With(a => a.GetAsync()), x => x.UserId == agent.UserId);
        Assert.NotNull(await With(a => a.SetActiveAsync(agent.UserId, active: true, manager)));   // cannot come back
        await using var db = fixture.NewContext();
        Assert.Equal("Deleted", (await db.Users.SingleAsync(u => u.UserId == agent.UserId)).Status);
        var log = await db.AuditLogs.Where(l => l.EntityType == "Agent" && l.EntityId == agent.UserId.ToString()).OrderBy(l => l.AuditId).ToListAsync();
        Assert.Equal(["AddAgent", "DeleteAgent"], log.Select(l => l.Action));
        Assert.All(log, l => Assert.Equal(manager, l.UserId));
    }

    [Fact]
    public async Task Edit_saves_name_and_email_but_not_a_taken_email()
    {
        var (manager, agent) = await SeedAgent();
        var (_, other) = await SeedAgent();
        var fresh = $"{Guid.NewGuid():N}@test.local";

        Assert.NotNull(await With(a => a.EditAsync(agent.UserId, new AgentFormDto { FullName = "X", Email = other.Email }, manager)));
        Assert.Null(await With(a => a.EditAsync(agent.UserId, new AgentFormDto { FullName = "Better Name", Email = fresh }, manager)));

        var row = (await With(a => a.GetAsync())).Single(x => x.UserId == agent.UserId);
        Assert.Equal(("Better Name", fresh), (row.FullName, row.Email));
    }

    [Theory]
    [InlineData("Customer")]
    [InlineData("Manager")]
    public async Task Only_agents_can_be_changed_here(string role)
    {
        var id = (await fixture.SeedCustomerAsync()).CustomerId;
        await using (var db = fixture.NewContext())
            await db.Users.Where(u => u.UserId == id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, role));

        Assert.NotNull(await With(a => a.EditAsync(id, new AgentFormDto { FullName = "X", Email = "x@test.local" }, id)));
        Assert.NotNull(await With(a => a.SetActiveAsync(id, active: false, id)));
        Assert.NotNull(await With(a => a.DeleteAsync(id, id)));
        Assert.DoesNotContain(await With(a => a.GetAsync()), x => x.UserId == id);
    }

    [Theory]
    [InlineData(nameof(ManagerController.AddAgent))]
    [InlineData(nameof(ManagerController.EditAgent))]
    [InlineData(nameof(ManagerController.SetAgentActive))]
    [InlineData(nameof(ManagerController.DeleteAgent))]
    public void Changes_are_POST_only_for_managers_and_need_the_antiforgery_token(string action)
    {
        Assert.Equal("Manager", typeof(ManagerController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        var method = typeof(ManagerController).GetMethod(action)!;
        Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }
}
