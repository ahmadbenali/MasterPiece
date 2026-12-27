using System.Text.Json;
using System.Text.RegularExpressions;
using NorthBank.Web.Models;

namespace NorthBank.Web.Services;

public static class LlmReply
{
    private static readonly string[] Levels = ["Low", "Medium", "High", "Critical"];

    // the {...} part of the reply, without the "thinking" some models write first
    private static string? JsonIn(string? content)
    {
        if (string.IsNullOrWhiteSpace(content)) return null;
        var text = Regex.Replace(content, "<think>.*?</think>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        return start < 0 || end < start ? null : text[start..(end + 1)];
    }

    // null = no summary
    public static string? ParseSummary(string? content)
    {
        if (JsonIn(content) is not string json) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("summary", out var s) || s.ValueKind != JsonValueKind.String) return null;
            var summary = s.GetString()!.Trim();
            if (summary.Length > AiSummary.MaxLength) summary = summary[..(AiSummary.MaxLength - 1)] + "…";
            return summary.Length == 0 ? null : summary;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    // null = no search words
    public static string? ParseSearch(string? content) => Read(content, root =>
        root.GetProperty("search").GetString()?.Trim() is { Length: > 0 } words ? words[..Math.Min(words.Length, 200)] : null);

    // null = no answer: Help shows the article instead
    public static HelpReply? ParseHelp(string? content) => Read(content, root =>
        root.GetProperty("answer").GetString()?.Trim() is { Length: > 0 and <= 3000 } text ? new HelpReply(
            Regex.Replace(text, @"(?<=[.:!?؟]) +(?=[2-9]\. )", "\n").Replace(": 1. ", ":\n1. ").Replace(". 1. ", ".\n1. "),   // each step on its own line
            root.GetProperty("article").GetInt32()) : null);

    private static T? Read<T>(string? content, Func<JsonElement, T?> read) where T : class
    {
        if (JsonIn(content) is not string json) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return read(doc.RootElement);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return null;
        }
    }

    // null = "no opinion": anything we cannot trust is dropped, it never becomes "safe"
    public static LlmOpinion? Parse(string? content)
    {
        if (JsonIn(content) is not string json) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (!root.TryGetProperty("score", out var s) || s.ValueKind != JsonValueKind.Number) return null;
            if (!root.TryGetProperty("level", out var l) || l.ValueKind != JsonValueKind.String) return null;

            var score = s.GetDecimal();
            var level = Levels.FirstOrDefault(x => x.Equals(l.GetString(), StringComparison.OrdinalIgnoreCase));
            if (score is < 0m or > 1m || level is null) return null;

            var reasons = new List<string>();
            if (root.TryGetProperty("reasons", out var r) && r.ValueKind == JsonValueKind.Array)
                foreach (var item in r.EnumerateArray().Where(i => i.ValueKind == JsonValueKind.String).Take(5))
                {
                    var reason = item.GetString()!.Trim();
                    if (reason.Length > 150) reason = reason[..150];
                    if (reason.Length > 0) reasons.Add(reason);
                }
            return new LlmOpinion(score, level, string.Join("; ", reasons));
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}
