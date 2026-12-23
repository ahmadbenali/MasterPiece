namespace NorthBank.Web.Models;

// what a staff member wrote about a held transfer. Never edited or deleted, so the history stays honest.
public class CaseNote
{
    public const int MaxLength = 1000;

    public long CaseNoteId { get; set; }
    public long AlertId { get; set; }            // the case: the alert of the held transfer
    public int UserId { get; set; }              // the staff member
    public string Text { get; set; } = "";
    public bool IsDecision { get; set; }         // true = the reason for approving or rejecting
    public DateTime CreatedAt { get; set; }
    public CaseFile? File { get; set; }

    // null = empty or too long. The browser sends a new line as two characters but counts it as one, so count it the same way.
    public static string? Clean(string? text)
    {
        text = text?.ReplaceLineEndings("\n").Trim();
        return string.IsNullOrEmpty(text) || text.Length > MaxLength ? null : text;
    }
}
