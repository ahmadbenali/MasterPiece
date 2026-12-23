using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using NorthBank.Web.DTOs;

namespace NorthBank.Web.Services;

// talks to any OpenAI-compatible /chat/completions endpoint (Groq now, Ollama later: only config changes)
public class GroqLlmClient(HttpClient http, IOptions<LlmOptions> options) : IFraudLlmClient
{
    public async Task<LlmOpinion?> AskAsync(string model, RiskFacts facts, CancellationToken ct) =>
        LlmReply.Parse(await SendAsync(model, LlmPrompt.System, LlmPrompt.User(facts), ct));

    public async Task<string?> SummarizeAsync(string model, IReadOnlyList<ModelOpinionDto> opinions, CancellationToken ct) =>
        LlmReply.ParseSummary(await SendAsync(model, LlmPrompt.SummarySystem, LlmPrompt.SummaryUser(opinions), ct));

    // the text the model answered; null = any error
    private async Task<string?> SendAsync(string model, string system, string user, CancellationToken ct)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.ApiKey)) return null;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(o.TimeoutSeconds));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, o.BaseUrl.TrimEnd('/') + "/chat/completions")
            {
                Content = JsonContent.Create(new
                {
                    model,
                    temperature = 0,
                    response_format = new { type = "json_object" },
                    messages = new[]
                    {
                        new { role = "system", content = system },
                        new { role = "user", content = user },
                    },
                }),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.ApiKey);

            using var response = await http.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode) return null;

            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
            var choices = doc.RootElement.GetProperty("choices");
            if (choices.GetArrayLength() == 0) return null;
            return choices[0].GetProperty("message").GetProperty("content").GetString();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException
                                      or KeyNotFoundException or InvalidOperationException)
        {
            return null;   // never log the reply or the key
        }
    }
}
