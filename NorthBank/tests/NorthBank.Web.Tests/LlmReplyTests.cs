using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

public class LlmReplyTests
{
    private const string Good = """{"score":0.8,"level":"High","reasons":["new recipient","big amount"]}""";

    [Fact]
    public void Valid_json_is_parsed()
    {
        var o = LlmReply.Parse(Good)!;
        Assert.Equal(0.8m, o.Score);
        Assert.Equal("High", o.Level);
        Assert.Equal("new recipient; big amount", o.Reasoning);
    }

    [Fact]
    public void Code_fence_and_think_block_are_ignored()
    {
        var o = LlmReply.Parse("<think>hmm {not json}</think>\n```json\n" + Good + "\n```");
        Assert.Equal("High", o!.Level);
        Assert.Equal(0.8m, o.Score);
    }

    [Fact]
    public void Level_is_case_insensitive()
    {
        Assert.Equal("High", LlmReply.Parse("""{"score":0.8,"level":"high"}""")!.Level);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("""{"score":1.5,"level":"High"}""")]
    [InlineData("""{"score":-0.1,"level":"Low"}""")]
    [InlineData("""{"score":"0.8","level":"High"}""")]
    [InlineData("""{"score":0.8,"level":"Severe"}""")]
    [InlineData("""{"score":0.8}""")]
    [InlineData("""{"level":"High"}""")]
    public void Bad_replies_are_no_opinion(string? content)
    {
        Assert.Null(LlmReply.Parse(content));
    }

    [Fact]
    public void Reasons_are_cut()
    {
        var long300 = new string('a', 300);
        var reasons = string.Join(",", Enumerable.Repeat($"\"{long300}\"", 8));
        var o = LlmReply.Parse($$"""{"score":0.5,"level":"Medium","reasons":[{{reasons}}]}""")!;
        var parts = o.Reasoning.Split("; ");
        Assert.Equal(5, parts.Length);
        Assert.All(parts, p => Assert.True(p.Length <= 150));

        var xss = LlmReply.Parse("""{"score":0.5,"level":"Medium","reasons":["<script>x</script>"]}""")!;
        Assert.Equal("<script>x</script>", xss.Reasoning);
    }

    [Fact]
    public void Prompt_has_features_only()
    {
        var facts = new RiskFacts(2000m, 250m, 4, true, 3, 2500m, 3000m, 1, 0);
        var user = LlmPrompt.User(facts);
        Assert.Contains("2000", user);
        Assert.Contains("3000", user);   // the daily limit
        Assert.Contains("250", user);    // the average
        // raw numbers only: the models must not see the rule result, or they copy it
        Assert.DoesNotContain("rule", user, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UnusualAmount", user);
        Assert.DoesNotContain("High", user);
        Assert.Contains("\"score\"", LlmPrompt.System);
        Assert.Contains("JSON", LlmPrompt.System);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("no json here")]
    [InlineData("[]")]
    [InlineData("{\"summary\":5}")]
    [InlineData("{\"summary\":\"  \"}")]
    [InlineData("{\"other\":\"x\"}")]
    [InlineData("{broken}")]
    public void A_bad_summary_is_dropped(string? content) => Assert.Null(LlmReply.ParseSummary(content));

    [Fact]
    public void A_long_summary_is_cut_to_what_the_table_holds() =>
        Assert.Equal(NorthBank.Web.Models.AiSummary.MaxLength,
            LlmReply.ParseSummary("<think>{x}</think>{\"summary\":\"" + new string('a', 5000) + "\"}")!.Length);
}
