using System.Diagnostics.CodeAnalysis;
using Telegram.Bot.Types;

namespace Gcb.Core.Updates;

/// <summary> Maps a Telegram update to the application's <see cref="ChatUpdate"/> shape. </summary>
[ExcludeFromCodeCoverage]
public static class ChatUpdateMapper
{
    /// <summary> Maps a Telegram <paramref name="update"/> to a <see cref="ChatUpdate"/>, or null when it carries no chat. </summary>
    public static ChatUpdate? Map(Update update)
    {
        var message = update.Message;
        if (message is null)
        {
            return null;
        }

        var text = message.Text;
        return new ChatUpdate
        {
            UpdateId = update.Id,
            ChatId = message.Chat.Id,
            Kind = text is null ? ChatUpdateKind.Other : ChatUpdateKind.TextMessage,
            SenderId = message.From?.Id,
            SenderUsername = message.From?.Username,
            Text = text,
            MessageTimestamp = message.Date,
        };
    }
}
