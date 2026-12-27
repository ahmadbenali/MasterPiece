namespace NorthBank.Web.Services;

// the "Llm" section of appsettings; ApiKey comes from dotnet user-secrets, never from a file in git
public class LlmOptions
{
    public const string Section = "Llm";
    public string BaseUrl { get; set; } = "https://api.groq.com/openai/v1";
    public string ApiKey { get; set; } = "";
    public int TimeoutSeconds { get; set; } = 20;
    public int PollSeconds { get; set; } = 5;
    public int MaxTries { get; set; } = 3;
    public int RetryGapSeconds { get; set; } = 60;   // wait between tries of one transfer and model: a 429 needs the rate-limit window to pass
    public List<LlmModelOption> Models { get; set; } = [];
    public string SummaryModel { get; set; } = "";   // writes the summary of the opinions; empty = no summary
    public string HelpModel { get; set; } = "";      // answers in the Help panel; empty = Help shows the articles without AI
}

// one model: ModelId is its row in FraudModels, Name is the id the provider knows
public class LlmModelOption
{
    public int ModelId { get; set; }
    public string Name { get; set; } = "";
}
