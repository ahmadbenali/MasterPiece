using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

// one database per test (not per class): the service looks at every recent transfer, so tests must not share rows
public class LlmAssessmentServiceTests : IAsyncLifetime
{
    private readonly DbFixture fixture = new();
    public Task InitializeAsync() => fixture.InitializeAsync();
    public Task DisposeAsync() => fixture.DisposeAsync();

    private class FakeLlm(Func<string, LlmOpinion?> reply) : IFraudLlmClient
    {
        public List<string> Calls { get; } = [];
        public RiskFacts? LastFacts { get; private set; }
        public Task<LlmOpinion?> AskAsync(string model, RiskFacts facts, CancellationToken ct)
        {
            lock (Calls) Calls.Add(model);
            LastFacts = facts;
            return Task.FromResult(reply(model));
        }

        public string? SummaryText { get; set; } = "Two agree.";
        public List<IReadOnlyList<ModelOpinionDto>> SummaryCalls { get; } = [];
        public Task<string?> SummarizeAsync(string model, IReadOnlyList<ModelOpinionDto> opinions, CancellationToken ct)
        {
            SummaryCalls.Add(opinions);
            return Task.FromResult(SummaryText);
        }
    }

    private static LlmOpinion Opinion(string level = "High") => new(0.8m, level, "because");

    private static LlmOptions Options3(int maxTries = 3, int gap = 0) => new()
    {
        MaxTries = maxTries, RetryGapSeconds = gap, SummaryModel = "writer",
        Models = [new() { ModelId = 2, Name = "m2" }, new() { ModelId = 3, Name = "m3" }, new() { ModelId = 4, Name = "m4" }],
    };

    private LlmAssessmentService Service(FakeLlm llm, NorthBank.Web.Data.NorthBankDbContext db, LlmTryCounter? counter = null, int maxTries = 3, int gap = 0) =>
        new(db, llm, Microsoft.Extensions.Options.Options.Create(Options3(maxTries, gap)), counter ?? new LlmTryCounter());

    // a transfer with its rule assessment; returns the transfer's id
    private async Task<long> AddTransferAsync(Account from, decimal amount, string level, string status = "OnHold",
        TimeSpan? age = null, string[]? factors = null, RiskFacts? facts = null, bool withFeatures = true)
    {
        await using var db = fixture.NewContext();
        var t = new Transaction
        {
            TransactionRef = "TX-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(), AccountId = from.AccountId,
            Direction = "Debit", TransactionType = "Transfer", Rail = "SWIFT", Amount = amount, Status = status,
            CounterpartyName = "Someone", CreatedAt = DateTime.UtcNow - (age ?? TimeSpan.Zero),
        };
        db.Transactions.Add(t);
        await db.SaveChangesAsync();
        db.FraudAssessments.Add(new FraudAssessment
        {
            TransactionId = t.TransactionId, ModelId = 1, RiskScore = level == "High" ? 0.75m : 0.5m, RiskLevel = level,
            AssessedAt = DateTime.UtcNow,
            Features = withFeatures ? JsonSerializer.Serialize(facts ?? new RiskFacts(amount, null, 0, true, 1, amount, null, 0, 0)) : null,
            Factors = (factors ?? ["NewRecipient"]).Select(f => new AssessmentFactor { FactorName = f, Weight = 0.25m }).ToList(),
        });
        await db.SaveChangesAsync();
        return t.TransactionId;
    }

    private async Task<List<FraudAssessment>> LlmRowsAsync(long transactionId)
    {
        await using var db = fixture.NewContext();
        return await db.FraudAssessments.Where(a => a.TransactionId == transactionId && a.ModelId > 1).OrderBy(a => a.ModelId).ToListAsync();
    }

    [Fact]
    public async Task Medium_transfer_gets_three_opinions()
    {
        var account = await fixture.SeedCustomerAsync();
        var id = await AddTransferAsync(account, 500m, "Medium");
        var llm = new FakeLlm(_ => Opinion());
        await using var db = fixture.NewContext();

        var saved = await Service(llm, db).AssessPendingAsync(CancellationToken.None);

        Assert.Equal(3, saved);
        Assert.Equal(3, llm.Calls.Count);
        var rows = await LlmRowsAsync(id);
        Assert.Equal([2, 3, 4], rows.Select(r => r.ModelId));
        Assert.All(rows, r => { Assert.Equal("because", r.Reasoning); Assert.Equal("High", r.RiskLevel); });
    }

    [Fact]
    public async Task Low_transfer_is_never_sent()
    {
        var account = await fixture.SeedCustomerAsync();
        var id = await AddTransferAsync(account, 5m, "Low");
        var llm = new FakeLlm(_ => Opinion());
        await using var db = fixture.NewContext();

        Assert.Equal(0, await Service(llm, db).AssessPendingAsync(CancellationToken.None));

        Assert.Empty(llm.Calls);
        Assert.Empty(await LlmRowsAsync(id));
    }

    [Fact]
    public async Task Second_pass_asks_nobody()
    {
        var account = await fixture.SeedCustomerAsync();
        await AddTransferAsync(account, 500m, "Medium");
        var llm = new FakeLlm(_ => Opinion());
        await using var db = fixture.NewContext();
        var service = Service(llm, db);

        await service.AssessPendingAsync(CancellationToken.None);
        Assert.Equal(0, await service.AssessPendingAsync(CancellationToken.None));

        Assert.Equal(3, llm.Calls.Count);
    }

    [Fact]
    public async Task A_failed_model_is_asked_again_alone()
    {
        var account = await fixture.SeedCustomerAsync();
        var id = await AddTransferAsync(account, 500m, "Medium");
        var m3Ready = false;
        var llm = new FakeLlm(m => m == "m3" && !m3Ready ? null : Opinion());
        await using var db = fixture.NewContext();
        var service = Service(llm, db);

        Assert.Equal(2, await service.AssessPendingAsync(CancellationToken.None));
        Assert.Equal([2, 4], (await LlmRowsAsync(id)).Select(r => r.ModelId));

        m3Ready = true;
        llm.Calls.Clear();
        Assert.Equal(1, await service.AssessPendingAsync(CancellationToken.None));
        Assert.Equal(["m3"], llm.Calls);
        Assert.Equal(3, (await LlmRowsAsync(id)).Count);
    }

    [Fact]
    public async Task A_failed_model_waits_before_the_next_try()
    {
        // 429 means "wait": retrying every 5-second tick would burn all tries inside one rate-limit window
        var account = await fixture.SeedCustomerAsync();
        await AddTransferAsync(account, 500m, "Medium");
        var llm = new FakeLlm(m => m == "m3" ? null : Opinion());
        await using var db = fixture.NewContext();
        var service = Service(llm, db, gap: 3600);

        for (var i = 0; i < 4; i++) await service.AssessPendingAsync(CancellationToken.None);

        Assert.Equal(1, llm.Calls.Count(c => c == "m3"));
    }

    [Fact]
    public async Task Tries_stop_after_MaxTries()
    {
        var account = await fixture.SeedCustomerAsync();
        var id = await AddTransferAsync(account, 500m, "Medium");
        var llm = new FakeLlm(m => m == "m3" ? null : Opinion());
        await using var db = fixture.NewContext();
        var service = Service(llm, db);

        for (var i = 0; i < 5; i++) await service.AssessPendingAsync(CancellationToken.None);

        Assert.Equal(3, llm.Calls.Count(c => c == "m3"));
        Assert.Equal(1, llm.Calls.Count(c => c == "m2"));
        Assert.Equal(2, (await LlmRowsAsync(id)).Count);
    }

    [Fact]
    public async Task Old_completed_transfer_is_ignored_but_old_held_one_is_not()
    {
        var account = await fixture.SeedCustomerAsync();
        await AddTransferAsync(account, 500m, "Medium", status: "Completed", age: TimeSpan.FromHours(2));
        var llm = new FakeLlm(_ => Opinion());
        await using var db = fixture.NewContext();
        await Service(llm, db).AssessPendingAsync(CancellationToken.None);
        Assert.Empty(llm.Calls);

        await AddTransferAsync(account, 500m, "High", status: "OnHold", age: TimeSpan.FromHours(2));
        await Service(llm, db).AssessPendingAsync(CancellationToken.None);
        Assert.Equal(3, llm.Calls.Count);
    }

    [Fact]
    public async Task Models_get_the_stored_raw_numbers_and_nothing_else()
    {
        var account = await fixture.SeedCustomerAsync();
        var stored = new RiskFacts(2000m, 250m, 4, true, 3, 2500m, 3000m, 1, 2);
        await AddTransferAsync(account, 2000m, "High", factors: ["NewRecipient", "UnusualAmount"], facts: stored);
        var llm = new FakeLlm(_ => Opinion());
        await using var db = fixture.NewContext();

        await Service(llm, db).AssessPendingAsync(CancellationToken.None);

        Assert.Equal(stored, llm.LastFacts);
    }

    [Fact]
    public async Task Transfer_without_stored_numbers_is_skipped()
    {
        var account = await fixture.SeedCustomerAsync();
        var id = await AddTransferAsync(account, 500m, "Medium", withFeatures: false);   // scored before this feature existed
        var llm = new FakeLlm(_ => Opinion());
        await using var db = fixture.NewContext();

        Assert.Equal(0, await Service(llm, db).AssessPendingAsync(CancellationToken.None));

        Assert.Empty(llm.Calls);
        Assert.Empty(await LlmRowsAsync(id));
    }

    [Fact]
    public async Task The_summary_is_written_once_and_only_after_every_model_answered()
    {
        var account = await fixture.SeedCustomerAsync();
        var id = await AddTransferAsync(account, 500m, "High");
        var ready = false;
        var llm = new FakeLlm(m => m == "m4" && !ready ? null : Opinion(m == "m2" ? "Medium" : "High"));
        await using var db = fixture.NewContext();
        var service = Service(llm, db);

        await service.AssessPendingAsync(CancellationToken.None);
        Assert.Equal(0, await service.SummarizePendingAsync(CancellationToken.None));
        Assert.Empty(llm.SummaryCalls);
        var early = (await new FraudReviewService(db).GetCaseAsync(id))!;
        Assert.Null(early.Summary);
        Assert.Equal("The 2 models that answered disagree: 1 High, 1 Medium. Scores from 0.80 to 0.80.", early.OpinionComparison);

        ready = true;
        await service.AssessPendingAsync(CancellationToken.None);
        Assert.Equal(1, await service.SummarizePendingAsync(CancellationToken.None));
        Assert.Equal(0, await service.SummarizePendingAsync(CancellationToken.None));

        Assert.Equal(3, Assert.Single(llm.SummaryCalls).Count);
        var page = (await new FraudReviewService(db).GetCaseAsync(id))!;
        Assert.Equal(new OpinionSummaryDto("Two agree.", "writer"), page.Summary);
        Assert.Equal("The 3 models that answered disagree: 2 High, 1 Medium. Scores from 0.80 to 0.80.", page.OpinionComparison);
        Assert.Equal(3, page.Opinions.Count);   // the summary is not a fourth opinion
    }

    [Fact]
    public async Task A_failed_summary_saves_nothing_and_stops_after_MaxTries()
    {
        var account = await fixture.SeedCustomerAsync();
        var id = await AddTransferAsync(account, 500m, "High");
        var llm = new FakeLlm(_ => Opinion()) { SummaryText = null };
        await using var db = fixture.NewContext();
        var service = Service(llm, db);
        await service.AssessPendingAsync(CancellationToken.None);

        for (var i = 0; i < 5; i++) await service.SummarizePendingAsync(CancellationToken.None);

        Assert.Equal(3, llm.SummaryCalls.Count);
        var page = (await new FraudReviewService(db).GetCaseAsync(id))!;
        Assert.Null(page.Summary);
        Assert.Equal("The 3 models that answered agree: 3 High. Scores from 0.80 to 0.80.", page.OpinionComparison);
    }

    [Fact]
    public async Task Duplicate_row_is_ignored()
    {
        var account = await fixture.SeedCustomerAsync();
        var id = await AddTransferAsync(account, 500m, "Medium");
        var llm = new FakeLlm(_ => Opinion());
        await using var db = fixture.NewContext();
        // another worker saved model 2 between our read and our save: simulate with a model that, when asked, inserts the row first
        var racing = new FakeLlm(m =>
        {
            if (m == "m2")
            {
                using var other = fixture.NewContext();
                other.FraudAssessments.Add(new FraudAssessment { TransactionId = id, ModelId = 2, RiskScore = 0.1m, RiskLevel = "Low", AssessedAt = DateTime.UtcNow });
                other.SaveChanges();
            }
            return Opinion();
        });

        await Service(racing, db).AssessPendingAsync(CancellationToken.None);   // must not throw

        Assert.Single((await LlmRowsAsync(id)), r => r.ModelId == 2);
        Assert.Equal("Low", (await LlmRowsAsync(id)).Single(r => r.ModelId == 2).RiskLevel);   // the first row wins
        Assert.Equal(3, (await LlmRowsAsync(id)).Count);   // the others were still saved
    }
}
