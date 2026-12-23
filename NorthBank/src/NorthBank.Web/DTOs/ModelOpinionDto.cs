namespace NorthBank.Web.DTOs;

// what one LLM said about a held transfer
public record ModelOpinionDto(string ModelName, decimal Score, string Level, string Reasoning)
{
    private static readonly string[] Levels = ["Critical", "High", "Medium", "Low"];

    // counted here and not by the AI, so it is always right; null = no model answered
    public static string? Compare(IReadOnlyList<ModelOpinionDto> opinions)
    {
        if (opinions.Count == 0) return null;
        if (opinions.Count == 1) return $"Only one model has answered: {opinions[0].Level}, score {opinions[0].Score:0.00}.";
        var counts = Levels.Select(l => (Level: l, Count: opinions.Count(o => o.Level == l))).Where(x => x.Count > 0).ToList();
        // says how many answered, so a missing answer never looks like agreement
        var agree = $"The {opinions.Count} models that answered {(counts.Count == 1 ? "agree" : "disagree")}";
        return $"{agree}: {string.Join(", ", counts.Select(x => $"{x.Count} {x.Level}"))}. " +
               $"Scores from {opinions.Min(o => o.Score):0.00} to {opinions.Max(o => o.Score):0.00}.";
    }
}
