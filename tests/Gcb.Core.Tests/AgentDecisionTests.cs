using Gcb.Core.Agent;

namespace Gcb.Core.Tests;

/// <summary> Parsing the model's output into a decision, degrading anything unusable to stay-silent. </summary>
public sealed class AgentDecisionTests
{
    [Fact]
    public void Parse_reads_a_reply_decision()
    {
        var decision = AgentDecision.Parse("""{"reply": true, "text": "lol same"}""");

        Assert.True(decision.Reply);
        Assert.Equal("lol same", decision.Text);
    }

    [Fact]
    public void Parse_reads_a_silent_decision()
    {
        var decision = AgentDecision.Parse("""{"reply": false, "text": null}""");

        Assert.False(decision.Reply);
        Assert.Null(decision.Text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json at all")]
    [InlineData("{ broken")]
    public void Parse_degrades_missing_or_malformed_output_to_silent(string? rawOutput)
    {
        var decision = AgentDecision.Parse(rawOutput);

        Assert.False(decision.Reply);
        Assert.Null(decision.Text);
    }

    [Theory]
    [InlineData("""{"reply": true, "text": null}""")]
    [InlineData("""{"reply": true, "text": ""}""")]
    [InlineData("""{"reply": true, "text": "   "}""")]
    public void Parse_treats_a_reply_without_text_as_silent(string rawOutput)
    {
        var decision = AgentDecision.Parse(rawOutput);

        Assert.False(decision.Reply);
        Assert.Null(decision.Text);
    }
}
