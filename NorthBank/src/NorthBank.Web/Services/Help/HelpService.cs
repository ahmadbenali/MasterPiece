using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using NorthBank.Web.DTOs;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

// RAG: find the articles this role may read, let a small model answer from them, and add the person's own numbers.
// It calls only methods that read, and the model has no tools, so a question can never change anything.
public class HelpService(IHelpLlmClient llm, IOptions<LlmOptions> options, ITransferService transfers, ICardService cards,
    ISubscriptionService subscriptions, ISpendingService spending, IConfirmationService confirmations,
    ICaseService cases, ICustomerAdminService customers, IFraudRuleService rules, IAgentService agents, IMemoryCache cache) : IHelpService
{
    private const double GoodShare = 0.6;   // the best article covers this much of the question: no need to ask the AI to rewrite it

    private const double EnoughShare = 0.45; // less than this without the AI: show links to the nearest articles, do not guess

    private const string Unknown = "I did not find an answer in the help articles. Try other words, or choose one of these questions.";
    private const string UnknownArabic = "لم أجد جوابًا في مقالات المساعدة. جرّب كلمات أخرى، أو اختر أحد هذه الأسئلة.";

    // what to show, before the person's own numbers are added. Article = null: nothing found, Near = articles that may help.
    private record Found(string Text, bool FromAi, HelpArticle? Article, IReadOnlyList<HelpArticle> Near, bool Save = false);

    public async Task<HelpAnswerDto> AskAsync(string role, int userId, HelpQuestionDto dto, CancellationToken ct)
    {
        var question = HelpPrompt.Hide(dto.Question.Trim());
        var previous = string.IsNullOrWhiteSpace(dto.Previous) ? null : HelpPrompt.Hide(dto.Previous.Trim());

        // Groq allows few requests a day, so a question that was already answered is not sent again.
        // The saved text has no personal data: the numbers are read again each time.
        var key = ("help", role, question.ToLowerInvariant(), previous?.ToLowerInvariant());
        if (!cache.TryGetValue(key, out Found? found))
        {
            found = await FindAsync(role, question, previous, ct);
            if (found.Save) cache.Set(key, found, TimeSpan.FromHours(12));
        }

        var articles = found!.Article is null ? found.Near : [found.Article];
        return new(found.Text, found.FromAi, articles.Select(a => new HelpSourceDto(a.Title, a.Url, a.Label)).ToList(),
            await NumbersAsync(role, userId, found.Article?.Numbers));
    }

    private async Task<Found> FindAsync(string role, string question, string? previous, CancellationToken ct)
    {
        // a suggested question: its article was written as the answer
        if (HelpLibrary.For(role).FirstOrDefault(a => a.Ask == question) is { } ready) return new(ready.Body, false, ready, []);

        var model = options.Value.HelpModel;
        var aiWorks = !string.IsNullOrWhiteSpace(model) && !string.IsNullOrWhiteSpace(options.Value.ApiKey);

        // 1. search. A short question after another one ("how do I change it?") or a weak match is first rewritten in clear English.
        var found = HelpLibrary.Search(role, question);
        var followUp = previous is not null && HelpLibrary.CountWords(question) <= 2;
        var arabic = HelpPrompt.IsArabic(question);
        string? english = null;
        if (aiWorks && (followUp || found.Count == 0 || found[0].Share < GoodShare))
        {
            english = await llm.InEnglishAsync(model, question, previous, ct);
            if (english is null) aiWorks = false;   // the AI is down or busy: do not wait for it a second time
            else
            {
                var better = HelpLibrary.Search(role, english);
                found = arabic ? HelpLibrary.Combine(followUp ? [] : found, better)
                    : better.Take(2).Concat(found).Concat(better).DistinctBy(m => m.Article).Take(3).ToList();
            }
        }
        // no AI to complete "how do I change it?": search together with the question before
        if (followUp && english is null && HelpLibrary.CountWords(question) <= 1)
            found = HelpLibrary.Combine(HelpLibrary.Search(role, question, 100), HelpLibrary.Search(role, $"{previous} {question}", 100));
        var articles = found.Select(m => m.Article).ToList();
        if (articles.Count == 0) return NotFound(question, aiWorks, []);

        // The small model writes and reads Arabic badly: it once told a customer that an active account was suspended.
        // So for Arabic it only helps to search, and the answer is the text that we wrote.
        if (arabic) return found[0].Share < EnoughShare ? NotFound(question, aiWorks, articles) : new(articles[0].Arabic ?? articles[0].Body, false, articles[0], [], aiWorks);

        // 2. answer from the articles. The model only picks a number; the link and the numbers come from our own article.
        if (aiWorks && await llm.AnswerAsync(model, articles, question, previous, english, ct) is { } reply)
            return reply.Article < 1 || reply.Article > articles.Count
                ? NotFound(question, true, [])
                : new(reply.Text, true, articles[reply.Article - 1], [], true);

        // 3. no AI: the best article is the answer, if it is about the question; if not, show the nearest ones
        return found[0].Share < EnoughShare ? NotFound(question, false, articles) : new(articles[0].Body, false, articles[0], []);
    }

    private static Found NotFound(string question, bool save, IReadOnlyList<HelpArticle> near) =>
        new(HelpPrompt.IsArabic(question) ? UnknownArabic : Unknown, false, null, near, save);

    // The role is checked again here: a wrong header in an article must not show staff numbers to a customer.
    private Task<HelpNumbersDto?> NumbersAsync(string role, int userId, string? name) => (role, name) switch
    {
        ("Customer", "limits") => LimitsAsync(userId),
        ("Customer", "held") => HeldAsync(userId),
        ("Customer", "card") => CardAsync(userId),
        ("Customer", "account") => AccountAsync(userId),
        ("Customer", "spending") => SpendingAsync(userId),
        ("Customer", "subscriptions") => SubscriptionsAsync(userId),
        ("Admin" or "Manager", "queue") => QueueAsync(userId),
        ("Admin" or "Manager", "newcustomers") => NewCustomersAsync(),
        ("Manager", "rules") => RulesAsync(),
        ("Manager", "agents") => AgentsAsync(),
        _ => Task.FromResult<HelpNumbersDto?>(null),
    };

    private static HelpNumbersDto? Box(string title, params (string Name, string Value)[] rows) =>
        new(title, rows.Select(r => new HelpNumberDto(r.Name, r.Value)).ToList());

    private static string When(DateTime utc) => $"{utc:d MMM HH:mm} UTC";

    private async Task<HelpNumbersDto?> LimitsAsync(int customerId) => await transfers.GetLimitsAsync(customerId) is not { } limits ? null
        : Box("Your limits today", ("You can still send", limits.LeftToday?.ToString("C") ?? "No daily limit"), ("Already sent or on hold", limits.SentToday.ToString("C")),
            ("Daily limit", limits.Daily?.ToString("C") ?? "None"), ("Limit for one transfer", (limits.PerTransfer ?? limits.Daily)?.ToString("C") ?? "None"));

    private async Task<HelpNumbersDto?> HeldAsync(int customerId)
    {
        var held = await transfers.GetHeldAsync(customerId);
        if (held.Count == 0) return Box("Your transfers on hold", ("On hold now", "None"));
        var waiting = (await confirmations.GetPendingAsync(customerId)).Count;
        return Box("Your transfers on hold", [.. held.Take(3).Select(t => ($"{t.Description}, {When(t.CreatedAt)}", t.Amount.ToString("C"))),
            ("Waiting for your answer", waiting == 0 ? "None" : waiting.ToString())]);
    }

    private async Task<HelpNumbersDto?> CardAsync(int customerId) => await cards.GetAsync(customerId) is not { } card ? null
        : Box($"Your card •••• {card.Last4}", ("Status", card.IsFrozen ? "Frozen" : "Active"), ("Online payments", card.OnlinePayments ? "On" : "Off"),
            ("Contactless", card.Contactless ? "On" : "Off"), ("Daily card limit", card.DailyLimit.ToString("C")));

    private async Task<HelpNumbersDto?> AccountAsync(int customerId) => (await transfers.GetAccountsAsync(customerId)).FirstOrDefault() is not { } account ? null
        : Box("Your account", ("Account number", account.AccountNumber), ("Type", account.AccountType), ("Status", account.Status), ("Balance", account.Balance.ToString("C")),
            ("In savings pots", account.InPots.ToString("C")));

    private async Task<HelpNumbersDto?> SpendingAsync(int customerId)
    {
        var month = await spending.GetInsightsAsync(customerId);
        return Box("This month", [("Money out", month.MoneyOut.ToString("C")), ("Money in", month.MoneyIn.ToString("C")),
            .. month.Categories.Take(3).Select(c => (c.Name ?? "Not sorted", c.Amount.ToString("C")))]);
    }

    private async Task<HelpNumbersDto?> SubscriptionsAsync(int customerId)
    {
        var mine = (await subscriptions.GetAsync(customerId, DateOnly.FromDateTime(DateTime.UtcNow))).Mine;
        return mine.Count == 0 ? Box("Your subscriptions", ("Subscriptions", "None"))
            : Box("Your subscriptions", [.. mine.Select(s => (s.Name, s.Status == "Active" ? $"{s.Amount:C}, next {s.NextPaymentDate:d MMM yyyy}" : s.Status))]);
    }

    private static string ManagerLimits(FraudRule rule) => $"{rule.ManagerAmount:C} or more, or a score of {rule.ManagerScore:0.00} or more";

    private async Task<HelpNumbersDto?> QueueAsync(int staffId)
    {
        var page = await cases.GetAsync();
        return Box("Cases now", ("Waiting for a decision", page.Open.Count.ToString()), ("Taken by nobody", page.Open.Count(c => c.AssignedToId is null).ToString()),
            ("Taken by you", page.Open.Count(c => c.AssignedToId == staffId).ToString()),
            ("Oldest since", page.Open.Count == 0 ? "—" : When(page.Open.Min(c => c.OpenedAt))), ("Closed today", page.ClosedToday.ToString()),
            ("Only a manager decides", ManagerLimits(page.Rule)));
    }

    private async Task<HelpNumbersDto?> NewCustomersAsync()
    {
        var waiting = (await customers.GetApplicationsAsync()).Where(a => a.Status == "Pending").ToList();
        return Box("New customers now", ("Waiting for approval", waiting.Count.ToString()), ("Oldest since", waiting.Count == 0 ? "—" : When(waiting[0].CreatedAt)));
    }

    private async Task<HelpNumbersDto?> RulesAsync()
    {
        var rule = (await rules.GetAsync()).Rule;
        return Box("Fraud rules now", ("Hold score", rule.HoldScore.ToString("0.00")), ("Large amount", rule.LargeAmount.ToString("C")),
            ("Fast transfers", $"{rule.FastTransfers} in 10 minutes"),
            ("Only a manager decides", ManagerLimits(rule)));
    }

    private async Task<HelpNumbersDto?> AgentsAsync()
    {
        var all = await agents.GetAsync();
        return Box("Your agents", ("Active", all.Count(a => a.Status == "Active").ToString()), ("Suspended", all.Count(a => a.Status == "Suspended").ToString()));
    }
}
