using Microsoft.Extensions.Options;

namespace NorthBank.Web.Services;

// runs the LLM committee in the background, after transfers are saved
public class LlmAssessmentWorker(IServiceScopeFactory scopes, IOptions<LlmOptions> options,
    ILogger<LlmAssessmentWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.ApiKey))
        {
            log.LogInformation("Llm:ApiKey is not set: the LLM committee is off.");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<ILlmAssessmentService>();
                await service.AssessPendingAsync(stoppingToken);
                await service.SummarizePendingAsync(stoppingToken);   // after the opinions are saved, so it cannot influence them
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                log.LogWarning("LLM pass failed: {Type}", ex.GetType().Name);   // type only: never the key or a reply
            }

            // the next pass starts only after this one ended, so passes never overlap
            try { await Task.Delay(TimeSpan.FromSeconds(o.PollSeconds), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
