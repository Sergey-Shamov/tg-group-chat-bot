using System.Text.Json;
using Gcb.Core.Agent;
using Gcb.Core.Updates;

namespace Gcb.Core.Tests;

/// <summary> Building the agent's turn input from a claimed batch: text updates map through, non-text are excluded. </summary>
public sealed class AgentInputTests
{
    [Fact]
    public void FromBatch_maps_text_updates_in_order()
    {
        var batch = Batch(
            Text("alice", "hello", At(0)),
            Text("bob", "hi there", At(5)));

        var input = AgentInput.FromBatch(batch);

        Assert.Equal(2, input.Count);
        Assert.Equal("alice", input[0].UserName);
        Assert.Equal("hello", input[0].Text);
        Assert.Equal(At(0), input[0].Timestamp);
        Assert.Equal("bob", input[1].UserName);
        Assert.Equal("hi there", input[1].Text);
    }

    [Fact]
    public void FromBatch_excludes_non_text_updates()
    {
        var batch = Batch(
            Text("alice", "hello", At(0)),
            NonText(At(1)),
            Text("bob", "bye", At(2)));

        var input = AgentInput.FromBatch(batch);

        Assert.Equal(["hello", "bye"], input.Select(message => message.Text));
    }

    [Fact]
    public void FromBatch_yields_no_input_when_all_updates_are_non_text()
    {
        var batch = Batch(
            NonText(At(0)),
            NonText(At(1)));

        var input = AgentInput.FromBatch(batch);

        Assert.Empty(input);
    }

    [Fact]
    public void Serialize_writes_a_json_array_of_the_messages()
    {
        var batch = Batch(Text("alice", "hello", At(0)));

        var json = AgentInput.Serialize(AgentInput.FromBatch(batch));

        using var document = JsonDocument.Parse(json);
        Assert.Equal(JsonValueKind.Array, document.RootElement.ValueKind);
        var element = Assert.Single(document.RootElement.EnumerateArray().ToList());
        Assert.Equal("alice", element.GetProperty("userName").GetString());
        Assert.Equal("hello", element.GetProperty("text").GetString());
    }

    private static DateTimeOffset At(int seconds) => DateTimeOffset.UnixEpoch.AddSeconds(seconds);

    private static ClaimedUpdate Text(string user, string text, DateTimeOffset timestamp) =>
        new()
        {
            RowId = 0,
            Update = new ChatUpdate
            {
                UpdateId = 0,
                ChatId = 1,
                Kind = ChatUpdateKind.TextMessage,
                SenderUsername = user,
                Text = text,
                MessageTimestamp = timestamp,
            },
        };

    private static ClaimedUpdate NonText(DateTimeOffset timestamp) =>
        new()
        {
            RowId = 0,
            Update = new ChatUpdate
            {
                UpdateId = 0,
                ChatId = 1,
                Kind = ChatUpdateKind.Other,
                MessageTimestamp = timestamp,
            },
        };

    private static ClaimedBatch Batch(params ClaimedUpdate[] updates) =>
        new()
        {
            ChatId = 1,
            ClaimedAt = DateTimeOffset.UnixEpoch,
            Updates = updates,
        };
}
