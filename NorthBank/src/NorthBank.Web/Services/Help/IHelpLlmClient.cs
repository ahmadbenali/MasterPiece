namespace NorthBank.Web.Services;

// text in, text out: the model gets no tools and no data from the database. null = any error.
public interface IHelpLlmClient
{
    // the question in clear English: from any language, or one that continues the question before
    Task<string?> InEnglishAsync(string model, string question, string? previous, CancellationToken ct);

    Task<HelpReply?> AnswerAsync(string model, IReadOnlyList<HelpArticle> articles, string question, string? previous, string? english, CancellationToken ct);
}

// Article = the number of the article it used, from 1; 0 = the articles do not answer the question
public record HelpReply(string Text, int Article);
