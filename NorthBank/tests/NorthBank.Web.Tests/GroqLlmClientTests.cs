using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class GroqLlmClientTests
{
    private class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> reply) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string? Body { get; private set; }
        public int Calls { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            Request = request;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return reply(request);
        }
    }

    private static readonly RiskFacts Facts = new(2000m, 150m, 4, true, 1, 2000m, 2500m, 0, 0);
    private const string Content = """{"score":0.7,"level":"High","reasons":["x"]}""";

    private static HttpResponseMessage Ok(string content) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(new { choices = new[] { new { message = new { content } } } })),
    };

    private static GroqLlmClient Make(FakeHandler handler, string key = "test-key") =>
        new(new HttpClient(handler), Options.Create(new LlmOptions { ApiKey = key, TimeoutSeconds = 2 }));

    [Fact]
    public async Task Good_reply_gives_an_opinion()
    {
        var opinion = await Make(new FakeHandler(_ => Ok(Content))).AskAsync("m1", Facts, CancellationToken.None);
        Assert.Equal(0.7m, opinion!.Score);
    }

    [Fact]
    public async Task Request_is_correct()
    {
        var handler = new FakeHandler(_ => Ok(Content));
        await Make(handler).AskAsync("llama-x", Facts, CancellationToken.None);

        Assert.Equal(HttpMethod.Post, handler.Request!.Method);
        Assert.EndsWith("/chat/completions", handler.Request.RequestUri!.AbsolutePath);
        Assert.Equal("Bearer test-key", handler.Request.Headers.Authorization!.ToString());
        using var body = JsonDocument.Parse(handler.Body!);
        var root = body.RootElement;
        Assert.Equal("llama-x", root.GetProperty("model").GetString());
        Assert.Equal(0, root.GetProperty("temperature").GetInt32());
        Assert.Equal("json_object", root.GetProperty("response_format").GetProperty("type").GetString());
        Assert.Equal(2, root.GetProperty("messages").GetArrayLength());
        Assert.DoesNotContain("Mallory", handler.Body);
        Assert.DoesNotContain("GB29", handler.Body);
    }

    [Fact]
    public async Task Help_thinks_little_and_the_fraud_request_stays_the_same()
    {
        var handler = new FakeHandler(_ => Ok("""{"answer":"Hi.","article":1}"""));
        var reply = await Make(handler).AnswerAsync("small", [HelpLibrary.All[0]], "hello", null, null, CancellationToken.None);
        Assert.Equal(new HelpReply("Hi.", 1), reply);
        using (var help = JsonDocument.Parse(handler.Body!))
            Assert.Equal("low", help.RootElement.GetProperty("reasoning_effort").GetString());

        await Make(handler).AskAsync("m1", Facts, CancellationToken.None);
        using var fraud = JsonDocument.Parse(handler.Body!);
        Assert.Equal(["model", "temperature", "response_format", "messages"], fraud.RootElement.EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task Summary_sends_only_the_opinions_and_reads_the_text()
    {
        var handler = new FakeHandler(_ => Ok("""{"summary":" Two say High. "}"""));
        var text = await Make(handler).SummarizeAsync("writer", [new("Model A", 0.9m, "High", "new recipient")], CancellationToken.None);

        Assert.Equal("Two say High.", text);
        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("writer", body.RootElement.GetProperty("model").GetString());
        Assert.Equal("""[{"model":"Model A","level":"High","score":0.9,"reasons":"new recipient"}]""",
            body.RootElement.GetProperty("messages")[1].GetProperty("content").GetString());
    }

    public static IEnumerable<object[]> Failures() =>
    [
        [new Func<HttpRequestMessage, HttpResponseMessage>(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests))],
        [new Func<HttpRequestMessage, HttpResponseMessage>(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError))],
        [new Func<HttpRequestMessage, HttpResponseMessage>(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("oops") })],
        [new Func<HttpRequestMessage, HttpResponseMessage>(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"choices":[]}""") })],
        [new Func<HttpRequestMessage, HttpResponseMessage>(_ => throw new TaskCanceledException())],
        [new Func<HttpRequestMessage, HttpResponseMessage>(_ => throw new HttpRequestException("down"))],
    ];

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task No_opinion_cases(Func<HttpRequestMessage, HttpResponseMessage> reply)
    {
        Assert.Null(await Make(new FakeHandler(reply)).AskAsync("m1", Facts, CancellationToken.None));
    }

    [Fact]
    public async Task No_key_means_no_request()
    {
        var handler = new FakeHandler(_ => Ok(Content));
        Assert.Null(await Make(handler, key: "").AskAsync("m1", Facts, CancellationToken.None));
        Assert.Equal(0, handler.Calls);
    }
}
