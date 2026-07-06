using Gcb.Core.Updates;

namespace Gcb.Core.Tests.Fakes;

/// <summary> Builds <see cref="ClaimedBatch"/> instances for tests. </summary>
internal static class TestBatch
{
    /// <summary> A batch for the given chat holding one text update, claimed at the given time. </summary>
    public static ClaimedBatch ForChat(long chatId, DateTimeOffset claimedAt, string text = "hi") =>
        new()
        {
            ChatId = chatId,
            ClaimedAt = claimedAt,
            Updates =
            [
                new ClaimedUpdate
                {
                    RowId = 1,
                    Update = new ChatUpdate
                    {
                        UpdateId = 1,
                        ChatId = chatId,
                        Kind = ChatUpdateKind.TextMessage,
                        Text = text,
                        MessageTimestamp = claimedAt,
                    },
                },
            ],
        };
}
