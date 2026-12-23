using System.Globalization;

namespace NorthBank.Web.Services;

// pays the subscriptions that are due, once a minute, while the app runs
public class SubscriptionWorker(IServiceScopeFactory scopes, ILogger<SubscriptionWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        CultureInfo.CurrentCulture = new CultureInfo("en-US");   // $ in the saved messages, as on the pages
        while (!stoppingToken.IsCancellationRequested)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var due = new List<int>();
            await TryAsync("list", async s => due = await s.GetDueAsync(today));

            // a new scope for each payment: one that failed leaves nothing behind for the next one
            foreach (var id in due)
            {
                if (stoppingToken.IsCancellationRequested) return;
                await TryAsync($"payment {id}", s => s.PayAsync(id, today));
            }

            try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task TryAsync(string what, Func<ISubscriptionService, Task> work)
    {
        try
        {
            using var scope = scopes.CreateScope();
            await work(scope.ServiceProvider.GetRequiredService<ISubscriptionService>());
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Subscription {What} failed; it is tried again in a minute.", what);
        }
    }
}
