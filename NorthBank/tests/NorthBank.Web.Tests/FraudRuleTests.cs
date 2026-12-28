using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Controllers;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class FraudRuleTests(DbFixture fixture) : IClassFixture<DbFixture>, IAsyncLifetime
{
    // the rules are one shared row, so every test starts from the starting limits
    public async Task InitializeAsync()
    {
        await using var db = fixture.NewContext();
        await db.FraudRules.ExecuteUpdateAsync(s => s.SetProperty(r => r.HoldScore, 0.70m)
            .SetProperty(r => r.LargeAmount, 1000m).SetProperty(r => r.FastTransfers, 3)
            .SetProperty(r => r.ManagerAmount, 2250m).SetProperty(r => r.ManagerScore, 0.90m));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<FraudRulesPageDto> Page()
    {
        await using var db = fixture.NewContext();
        return await new FraudRuleService(db).GetAsync();
    }

    private async Task<string?> Save(FraudRulesFormDto form, int managerId)
    {
        await using var db = fixture.NewContext();
        return await new FraudRuleService(db).SaveAsync(form, managerId);
    }

    private async Task<FraudRulesFormDto> Form(decimal hold = 0.70m, decimal large = 1000m, int fast = 3, decimal amount = 2250m, decimal score = 0.90m) => new()
    {
        HoldScore = hold, LargeAmount = large, FastTransfers = fast, ManagerAmount = amount, ManagerScore = score, Reason = "Testing", Version = (await Page()).Rule.Version,
    };

    private async Task<SendOutcome> SendToNewRecipient(decimal amount)
    {
        var from = await fixture.SeedCustomerAsync(5000m);
        await using var db = fixture.NewContext();
        return (await new TransferService(db).SendAsync(from.CustomerId, new TransferDto
        {
            Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)),
            Recipient = "Some Person", Bank = "Other Bank", Amount = amount,
            Destination = "GB" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)),
        })).Outcome;
    }

    [Fact]
    public void Each_limit_changes_the_score()
    {
        var facts = new RiskFacts(500m, null, 0, true, 2, 500m, 2500m, 0, 0);   // only NewRecipient with the starting limits
        Assert.Equal(0.25m, RiskScorer.Score(facts, new FraudRule()).Score);
        Assert.Equal(0.65m, RiskScorer.Score(facts, new FraudRule { LargeAmount = 500m }).Score);
        Assert.Equal(0.45m, RiskScorer.Score(facts, new FraudRule { FastTransfers = 2 }).Score);
        Assert.Equal("High", RiskScorer.Score(facts, new FraudRule { LargeAmount = 500m, HoldScore = 0.65m }).Level);
    }

    [Fact]
    public async Task Saved_limits_decide_the_next_transfer()
    {
        var manager = (await fixture.SeedCustomerAsync()).CustomerId;
        Assert.Equal(SendOutcome.Sent, await SendToNewRecipient(1000m));   // 0.40 + 0.25 = 0.65, under 0.70

        Assert.Null(await Save(await Form(hold: 0.60m), manager));
        Assert.Equal(SendOutcome.Held, await SendToNewRecipient(1000m));

        Assert.Null(await Save(await Form(hold: 0.60m, large: 1500m), manager));
        Assert.Equal(SendOutcome.Sent, await SendToNewRecipient(1000m));   // no longer a large amount
    }

    [Fact]
    public async Task Save_logs_only_the_limits_that_changed()
    {
        var manager = (await fixture.SeedCustomerAsync()).CustomerId;
        var before = (await Page()).History.Count;

        Assert.Null(await Save(await Form(hold: 0.80m, large: 2500.50m), manager));

        var page = await Page();
        Assert.Equal((0.80m, 2500.50m, 3), (page.Rule.HoldScore, page.Rule.LargeAmount, page.Rule.FastTransfers));
        Assert.Equal(before + 2, page.History.Count);
        Assert.Contains(page.History.Take(2), h => h is { Rule: "Hold score", Change: "0.70 → 0.80. Reason: Testing", Manager: "Test Person" });
        Assert.Contains(page.History.Take(2), h => h is { Rule: "Large amount", Change: "$1,000.00 → $2,500.50. Reason: Testing" });
    }

    [Fact]
    public async Task Manager_limits_change_who_decides_a_transfer_already_on_hold()
    {
        var agent = await fixture.SeedCustomerAsync(5000m);
        var to = await fixture.SeedCustomerAsync(0m);
        await using var db = fixture.NewContext();
        await new TransferService(db).SendAsync(agent.CustomerId, new TransferDto
        {
            Reference = "TX-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)),
            Recipient = "Some Person", Bank = "NorthBank", Destination = to.AccountNumber, Amount = 2000m,
        });
        var alert = await (from a in db.FraudAlerts join t in db.Transactions on a.TransactionId equals t.TransactionId
                           where t.AccountId == agent.AccountId select a).AsNoTracking().SingleAsync();
        Assert.InRange(alert.CombinedRiskScore, 0.70m, 0.89m);
        Assert.Null(await new CaseService(db).TakeAsync(alert.AlertId, agent.CustomerId));
        async Task<(bool OnCase, bool OnList)> NeedsManager()
        {
            await using var read = fixture.NewContext();
            var list = await new CaseService(read).GetAsync();
            return ((await new FraudReviewService(read).GetCaseAsync(alert.TransactionId))!.NeedsManager,
                list.Rule.NeedsManager(2000m, list.Open.Single(c => c.CaseId == alert.AlertId).Score));
        }
        async Task<string?> Approve()
        {
            await using var one = fixture.NewContext();
            return await new FraudReviewService(one).ApproveAsync(alert.TransactionId, agent.CustomerId, "Admin", "Checked");
        }

        Assert.Equal((false, false), await NeedsManager());
        Assert.Null(await Save(await Form(amount: 2000m), agent.CustomerId));
        Assert.Equal((true, true), await NeedsManager());
        Assert.Contains("Only a manager", await Approve());
        Assert.Null(await Save(await Form(score: alert.CombinedRiskScore), agent.CustomerId));   // now only the score is too high
        Assert.Contains("Only a manager", await Approve());
        Assert.Contains((await Page()).History, h => h is { Rule: "Manager amount", Change: "$2,250.00 → $2,000.00. Reason: Testing" });
        Assert.Contains((await Page()).History, h => h.Rule == "Manager score");

        Assert.Null(await Save(await Form(), agent.CustomerId));                                 // raised again
        Assert.Equal((false, false), await NeedsManager());
        Assert.Null(await Approve());
    }

    [Fact]
    public async Task Refused_saves_change_and_log_nothing()
    {
        var manager = (await fixture.SeedCustomerAsync()).CustomerId;
        var old = await Form(hold: 0.90m);
        Assert.Null(await Save(await Form(fast: 5), manager));   // another manager was faster
        var before = await Page();

        Assert.Contains("Another manager", await Save(old, manager));
        Assert.Contains("Nothing changed", await Save(await Form(fast: 5), manager));
        Assert.Contains("two decimals", await Save(await Form(hold: 0.705m, fast: 5), manager));
        Assert.Contains("two decimals", await Save(await Form(fast: 5, score: 0.905m), manager));

        var after = await Page();
        Assert.Equal((before.Rule.HoldScore, before.Rule.FastTransfers, before.Rule.Version, before.History.Count),
            (after.Rule.HoldScore, after.Rule.FastTransfers, after.Rule.Version, after.History.Count));
    }

    [Fact]
    public async Task Two_saves_at_the_same_moment_only_one_wins()
    {
        var manager = (await fixture.SeedCustomerAsync()).CustomerId;
        await using var slow = fixture.NewContext();
        await slow.FraudRules.SingleAsync();   // this manager already read the row
        var slowForm = await Form(hold: 0.90m);
        Assert.Null(await Save(await Form(hold: 0.80m), manager));

        Assert.Contains("Another manager", await new FraudRuleService(slow).SaveAsync(slowForm, manager));
        Assert.Equal(0.80m, (await Page()).Rule.HoldScore);
    }

    [Theory]
    [InlineData(0.40, 1000, 3, 2250, 0.90, "ok")]
    [InlineData(1.01, 1000, 3, 2250, 0.90, "ok")]
    [InlineData(0.70, 0, 3, 2250, 0.90, "ok")]
    [InlineData(0.70, 1000, 1, 2250, 0.90, "ok")]
    [InlineData(0.70, 1000, 3, 0, 0.90, "ok")]
    [InlineData(0.70, 1000, 3, 2250, 0.40, "ok")]
    [InlineData(0.70, 1000, 3, 2250, 1.01, "ok")]
    [InlineData(0.70, 1000, 3, 2250, 0.90, " ")]
    public void The_form_refuses_bad_limits_and_an_empty_reason(double hold, double large, int fast, double amount, double score, string reason)
    {
        var form = new FraudRulesFormDto { HoldScore = (decimal)hold, LargeAmount = (decimal)large, FastTransfers = fast, ManagerAmount = (decimal)amount, ManagerScore = (decimal)score, Reason = reason };
        Assert.False(Validator.TryValidateObject(form, new ValidationContext(form), null, validateAllProperties: true));
    }

    [Theory]
    [InlineData(0.41)]
    [InlineData(1)]
    public void The_form_accepts_the_edges(double hold)
    {
        var form = new FraudRulesFormDto { HoldScore = (decimal)hold, LargeAmount = 1m, FastTransfers = 2, ManagerAmount = 1m, ManagerScore = (decimal)hold, Reason = "ok" };
        Assert.True(Validator.TryValidateObject(form, new ValidationContext(form), null, validateAllProperties: true));
    }

    [Fact]
    public async Task The_database_refuses_a_hold_score_that_is_too_high()
    {
        await using var db = fixture.NewContext();
        await Assert.ThrowsAnyAsync<Exception>(() => db.FraudRules.ExecuteUpdateAsync(s => s.SetProperty(r => r.HoldScore, 1.5m)));
    }

    [Fact]
    public void Only_a_manager_can_open_or_save_and_saving_needs_the_antiforgery_token()
    {
        var save = typeof(AdminController).GetMethod(nameof(AdminController.SaveRules))!;
        Assert.Equal("Manager", save.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        Assert.NotNull(save.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(save.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        Assert.Equal("Manager", typeof(AdminController).GetMethod(nameof(AdminController.Rules))!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
    }
}
