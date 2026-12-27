using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace NorthBank.Web.Services;

// one file in the Help folder. After "===" comes the same text in Arabic (customer articles).
// Audience: all, customer, staff (Admin and Manager) or manager.
public record HelpArticle(string Audience, string Title, string Keywords, string? Url, string? Label, string? Numbers, string? Ask, string Body, string? Arabic);

// Share: how much of the question this article covers, from 0 to 1 (rare words count more)
public record HelpMatch(HelpArticle Article, double Score, double Share);

// the "R" of RAG: finds the articles for a question, with keyword search (BM25)
public static class HelpLibrary
{
    public static readonly IReadOnlyList<HelpArticle> All = Load();

    private static readonly HashSet<string> StopWords = [.. """
        a an the i me my we our you your it its is are was were be been am do does did can could will would should shall may
        to of in on at for from with by and or but if then so that this these those there here have has had how what when where
        which who whom why please tell show want need like about just also get got im ive dont not no yes now him her his he she they them
        في من على الى عن هل ما ماذا كيف لماذا ليش شو هذا هذه انا انت هو هي مع او و ان اذا بدي اريد ممكن
        بقدر اقدر قادر عندي معي كمان لازم مبارح امبارح شلون ايش وش وين اللي يا لو سمحت من ما لم لا صار
        """.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(Normal)];

    // title and keywords count three times
    private static readonly Dictionary<HelpArticle, Dictionary<string, int>> Counts = All.ToDictionary(a => a, a =>
        Words($"{a.Title} {a.Title} {a.Title} {a.Keywords} {a.Keywords} {a.Keywords} {a.Ask} {a.Body}")
            .GroupBy(w => w).ToDictionary(g => g.Key, g => g.Count()));

    // the role decides which articles exist for this person, before anything is searched
    public static IReadOnlyList<HelpArticle> For(string role) => All.Where(a => a.Audience == "all" || role switch
    {
        "Customer" => a.Audience == "customer",
        "Admin" => a.Audience == "staff",
        "Manager" => a.Audience is "staff" or "manager",
        _ => false,
    }).ToList();

    public static IReadOnlyList<HelpMatch> Search(string role, string question, int take = 3)
    {
        var articles = For(role);
        var known = articles.SelectMany(a => Counts[a].Keys).ToHashSet();
        // an amount says nothing about the subject: "send 50" must not find "your latest 50 messages"
        var words = Words(Regex.Replace(question, @"\[number\]|\[email\]", " ")).Where(w => !w.All(char.IsDigit)).Distinct().Select(w => known.Contains(w) ? w : Closest(w, known) ?? w).Distinct().ToList();
        if (articles.Count == 0 || words.Count == 0) return [];

        var averageLength = articles.Average(a => Counts[a].Values.Sum());
        var weight = words.ToDictionary(w => w, w =>
        {
            var found = articles.Count(a => Counts[a].ContainsKey(w));
            return Math.Log(1 + (articles.Count - found + 0.5) / (found + 0.5));   // a word in few articles says more
        });
        return articles.Select(a =>
            {
                var counts = Counts[a];
                var hits = words.Where(counts.ContainsKey).ToList();
                var length = counts.Values.Sum() / averageLength;
                return new HelpMatch(a, hits.Sum(w => weight[w] * counts[w] * 2.2 / (counts[w] + 1.2 * (0.25 + 0.75 * length))),
                    hits.Sum(w => weight[w]) / weight.Values.Sum());
            })
            .Where(m => m.Score > 0).OrderByDescending(m => m.Score).Take(take).ToList();
    }

    // the search with the person's own words counts twice, the one with the AI's translation once
    public static IReadOnlyList<HelpMatch> Combine(IReadOnlyList<HelpMatch> own, IReadOnlyList<HelpMatch> translated) =>
        own.Concat(own).Concat(translated).GroupBy(m => m.Article).Select(g => new HelpMatch(g.Key, g.Sum(m => m.Score), g.Sum(m => m.Share) / 3))
            .OrderByDescending(m => m.Share).ThenByDescending(m => m.Score).Take(3).ToList();

    public static int CountWords(string text) => Words(text).Distinct().Count();

    // questions to start with: about the open page first
    public static IReadOnlyList<string> Suggestions(string role, string? page, int take = 4) =>
        For(role).Where(a => a.Ask is not null)
            .OrderByDescending(a => a.Url?.Split('#')[0].Equals(page?.TrimEnd('/'), StringComparison.OrdinalIgnoreCase) == true)
            .ThenBy(a => a.Audience == "all").Take(take).Select(a => a.Ask!).ToList();

    private static IEnumerable<string> Words(string text) =>
        Regex.Matches(Normal(text), @"[\p{L}\p{N}]+").Select(m => m.Value).Where(w => w.Length > 1 && !StopWords.Contains(w)).Select(Stem);

    // lower case, "don't" = "dont", and one way to write each Arabic letter
    private static string Normal(string text)
    {
        var plain = new StringBuilder();
        foreach (var c in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && c is not ('\'' or '’'))
                plain.Append(c switch { 'ة' => 'ه', 'ى' => 'ي', _ => c });
        return plain.ToString();
    }

    // "transfers", "transferred" -> "transfer"; "التحويل" -> "تحويل"
    private static string Stem(string word)
    {
        if (word[0] >= '\u0600')
        {
            foreach (var start in new[] { "وال", "بال", "لل", "ال" })
                if (word.StartsWith(start) && word.Length > start.Length + 2) { word = word[start.Length..]; break; }
            return word.Length > 4 && (word.EndsWith("ات") || word.EndsWith("تي")) ? word[..^2] : word.Length > 3 && (word.EndsWith('ي') || word.EndsWith('ه')) ? word[..^1] : word;
        }
        foreach (var end in new[] { "ing", "ed", "es", "s" })
            if (word.EndsWith(end) && word.Length > end.Length + 2 && !word.EndsWith("ss"))
            {
                word = word[..^end.Length];
                if (word[^1] == word[^2] && word[^1] is not ('s' or 'l')) word = word[..^1];   // "stopped" -> "stop"
                break;
            }
        return word.Length > 3 && word[^1] == 'e' ? word[..^1] : word;   // "freeze" and "freezing"
    }

    // a typing mistake: one letter different, missing, extra or swapped
    private static string? Closest(string word, HashSet<string> known) =>
        word.Length < 5 ? null : known.Where(k => k.Length >= 4 && k[0] == word[0] && OneAway(word, k)).Order().FirstOrDefault();

    private static bool OneAway(string a, string b)
    {
        if (Math.Abs(a.Length - b.Length) > 1) return false;
        var i = 0;
        while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
        if (a.Length == b.Length)
            return a[(i + 1)..] == b[(i + 1)..] || i + 1 < a.Length && a[i] == b[i + 1] && a[i + 1] == b[i] && a[(i + 2)..] == b[(i + 2)..];
        var (longer, shorter) = a.Length > b.Length ? (a, b) : (b, a);
        return longer[(i + 1)..] == shorter[i..];
    }

    private static List<HelpArticle> Load()
    {
        var program = typeof(HelpLibrary).Assembly;
        return program.GetManifestResourceNames().Where(n => n.EndsWith(".md")).Order().Select(name =>
        {
            using var reader = new StreamReader(program.GetManifestResourceStream(name)!);
            var parts = reader.ReadToEnd().ReplaceLineEndings("\n").Split("\n---\n", 2);
            var head = parts[0].Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1].Trim());
            var link = head.GetValueOrDefault("link")?.Split(" | ");
            return new HelpArticle(head["audience"], head["title"], head["keywords"], link?[0], link?[1],
                head.GetValueOrDefault("facts"), head.GetValueOrDefault("ask"), parts[1].Split("\n===\n")[0].Trim(), parts[1].Split("\n===\n").ElementAtOrDefault(1)?.Trim());
        }).ToList();
    }
}
