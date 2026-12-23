using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class LlmWorkerTests
{
    private class FakeService(Func<int, Task<int>> pass) : ILlmAssessmentService
    {
        public int Calls;
        public Task<int> AssessPendingAsync(CancellationToken ct) => pass(Interlocked.Increment(ref Calls));
        public int SummaryCalls;
        public Task<int> SummarizePendingAsync(CancellationToken ct) => Task.FromResult(Interlocked.Increment(ref SummaryCalls));
    }

    private static LlmAssessmentWorker Make(FakeService service, string key) => new(
        new ServiceCollection().AddSingleton<ILlmAssessmentService>(service).BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
        Options.Create(new LlmOptions { ApiKey = key, PollSeconds = 0 }),
        NullLogger<LlmAssessmentWorker>.Instance);

    [Fact]
    public async Task Worker_does_nothing_without_a_key()
    {
        var service = new FakeService(_ => Task.FromResult(0));
        var worker = Make(service, key: "");

        await worker.StartAsync(CancellationToken.None);
        await Task.Delay(100);
        await worker.StopAsync(CancellationToken.None);

        Assert.Equal(0, service.Calls);
    }

    [Fact]
    public async Task Worker_survives_an_exception()
    {
        var service = new FakeService(n => n == 1 ? throw new InvalidOperationException("boom") : Task.FromResult(0));
        var worker = Make(service, key: "k");

        await worker.StartAsync(CancellationToken.None);
        for (var i = 0; i < 50 && service.Calls < 3; i++) await Task.Delay(50);
        await worker.StopAsync(CancellationToken.None);

        Assert.True(service.Calls >= 3, $"worker stopped after {service.Calls} calls");
        Assert.True(service.SummaryCalls >= 1);   // every pass that worked also writes summaries
    }
}
