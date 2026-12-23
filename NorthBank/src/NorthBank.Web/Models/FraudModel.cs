namespace NorthBank.Web.Models;

// something that can judge a transfer: the rules now, the three LLMs later
public class FraudModel
{
    public int ModelId { get; set; }
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    public string ModelKind { get; set; } = "";     // Classifier / LLM
    public string? Provider { get; set; }
    public bool IsActive { get; set; } = true;
}
