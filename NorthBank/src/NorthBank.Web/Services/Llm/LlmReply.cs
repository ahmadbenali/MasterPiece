using System.Text.Json;
using System.Text.RegularExpressions;

namespace NorthBank.Web.Services;

public static class LlmReply
{
    private static readonly string[] Levels = ["Low", "Medium", "High", "Critical"];

    // null = "no opinion": anything we cannot trust is dropped, it never becomes "safe"
    public static LlmOpinion? Parse(string? content)
    {
        if (string.IsNullOrWhiteSpace(content)) return null;
        try
        {
            var text = Regex.Replace(content, "<think>.*?</think>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            var start = text.IndexOf('{');
            var end = text.LastIndexOf('}');
            if (start < 0 || end < start) return null;

            using var doc = JsonDocument.Parse(text[start..(end + 1)]);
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
