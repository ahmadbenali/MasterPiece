using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NorthBank.Web.Data;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public class LlmAssessmentService(NorthBankDbContext db, IFraudLlmClient client, IOptions<LlmOptions> options,
    LlmTryCounter tries) : ILlmAssessmentService
{
    private const int SummaryTries = 0;   // no model has id 0, so the summary has its own tries
    private const int RulesModelId = 1;   // the seeded "Rules" row in FraudModels

    public async Task<int> AssessPendingAsync(CancellationToken ct)
    {
        var o = options.Value;
        var modelIds = o.Models.Select(m => m.ModelId).ToList();
        var cutoff = DateTime.UtcNow.AddMinutes(-30);

        // Medium and High transfers that are still on hold or are new. The rule level only picks WHICH transfers
        // to ask about; the models get the raw numbers saved with the rule assessment (Features), not its result.
        var candidates = await (from a in db.FraudAssessments.AsNoTracking()
                                join t in db.Transactions.AsNoTracking() on a.TransactionId equals t.TransactionId
                                where a.ModelId == RulesModelId && (a.RiskLevel == "Medium" || a.RiskLevel == "High")
                                    && a.Features != null
                                    && t.Direction == "Debit" && (t.Status == "OnHold" || t.CreatedAt >= cutoff)
                                orderby t.TransactionId
                                select new { t.TransactionId, a.Features })
            .ToListAsync(ct);
        if (candidates.Count == 0) return 0;

        var ids = candidates.Select(c => c.TransactionId).ToList();
        var answered = (await db.FraudAssessments.AsNoTracking()
                .Where(a => ids.Contains(a.TransactionId) && modelIds.Contains(a.ModelId))
                .Select(a => new { a.TransactionId, a.ModelId }).ToListAsync(ct))
            .Select(a => (a.TransactionId, a.ModelId)).ToHashSet();

        var saved = 0;
        foreach (var c in candidates)   // one transfer at a time, so we stay under the provider's rate limit
        {
            var missing = o.Models.Where(m => !answered.Contains((c.TransactionId, m.ModelId))
                && tries.CanTry(c.TransactionId, m.ModelId, o.MaxTries, TimeSpan.FromSeconds(o.RetryGapSeconds))).ToList();
            if (missing.Count == 0) continue;

            RiskFacts? facts;
            try { facts = JsonSerializer.Deserialize<RiskFacts>(c.Features!); }
            catch (JsonException) { continue; }
            if (facts is null) continue;

            foreach (var m in missing) tries.Record(c.TransactionId, m.ModelId);
            var opinions = await Task.WhenAll(missing.Select(m => client.AskAsync(m.Name, facts, ct)));   // no database transaction open here

            for (var i = 0; i < missing.Count; i++)
            {
                if (opinions[i] is not { } opinion) continue;   // no opinion: save nothing, ask again on a later pass
                db.FraudAssessments.Add(new FraudAssessment
                {
                    TransactionId = c.TransactionId, ModelId = missing[i].ModelId, RiskScore = opinion.Score,
                    RiskLevel = opinion.Level, Reasoning = opinion.Reasoning, AssessedAt = DateTime.UtcNow,
                });
                try
                {
                    await db.SaveChangesAsync(ct);
                    saved++;
                }
                catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
                {
                    db.ChangeTracker.Clear();   // another pass saved this model first; its row stays
                }
            }
        }
        return saved;
    }

    public async Task<int> SummarizePendingAsync(CancellationToken ct)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.SummaryModel) || o.Models.Count == 0) return 0;
        var modelIds = o.Models.Select(m => m.ModelId).ToList();
        var cutoff = DateTime.UtcNow.AddMinutes(-30);

        // the same transfers as above, now with their saved opinions
        var rows = await (from a in db.FraudAssessments
                          where modelIds.Contains(a.ModelId)
                          join t in db.Transactions on a.TransactionId equals t.TransactionId
                          where t.Direction == "Debit" && (t.Status == "OnHold" || t.CreatedAt >= cutoff)
                              && !db.AiSummaries.Any(s => s.TransactionId == t.TransactionId)
                          join m in db.FraudModels on a.ModelId equals m.ModelId
                          orderby a.TransactionId, a.ModelId
                          select new { a.TransactionId, Opinion = new ModelOpinionDto(m.Name, a.RiskScore, a.RiskLevel, a.Reasoning ?? "") })
            .ToListAsync(ct);

        var saved = 0;
        foreach (var group in rows.GroupBy(r => r.TransactionId))
        {
            if (group.Count() < o.Models.Count) continue;   // a model has not answered yet
            if (!tries.CanTry(group.Key, SummaryTries, o.MaxTries, TimeSpan.FromSeconds(o.RetryGapSeconds))) continue;

            tries.Record(group.Key, SummaryTries);
            var text = await client.SummarizeAsync(o.SummaryModel, group.Select(r => r.Opinion).ToList(), ct);
            if (text is null) continue;   // the page still shows the comparison line; ask again on a later pass

            db.AiSummaries.Add(new AiSummary { TransactionId = group.Key, Text = text, Model = o.SummaryModel, CreatedAt = DateTime.UtcNow });
            try
            {
                await db.SaveChangesAsync(ct);
                saved++;
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                db.ChangeTracker.Clear();   // another pass saved it first; its row stays
            }
        }
        return saved;
    }
}
