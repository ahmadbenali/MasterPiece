namespace NorthBank.Web.Models;

// a short text about the saved LLM opinions on one transfer, written by one more LLM call. It never decides anything.
public class AiSummary
{
    public const int MaxLength = 600;

    public long TransactionId { get; set; }
    public string Text { get; set; } = "";
    public string Model { get; set; } = "";      // the provider's name of the model that wrote it
    public DateTime CreatedAt { get; set; }
}
