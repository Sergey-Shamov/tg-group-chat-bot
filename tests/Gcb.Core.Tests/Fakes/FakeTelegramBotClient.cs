using Telegram.Bot;
using Telegram.Bot.Args;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Requests.Abstractions;
using Telegram.Bot.Types;

namespace Gcb.Core.Tests.Fakes;

/// <summary>
///     A fake <see cref="ITelegramBotClient"/> that scripts the outcome of a send: it returns a message on success
///     or throws a configured exception. Only <see cref="SendRequest{TResponse}"/> is exercised (the path
///     <c>SendMessage</c> funnels through); the rest of the interface is unused in these tests.
/// </summary>
public sealed class FakeTelegramBotClient : ITelegramBotClient
{
    /// <summary> When set, SendRequest throws this instead of returning; used to simulate send failures. </summary>
    public Exception? SendThrows { get; set; }

    /// <summary> How many send requests were made. </summary>
    public int SendCount { get; private set; }

    public bool LocalBotServer => false;
    public long BotId => 1;
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(100);
    public IExceptionParser ExceptionsParser { get; set; } = null!;

    public Task<TResponse> SendRequest<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        SendCount++;
        if (SendThrows is not null)
            throw SendThrows;

        // Success: SendMessage expects a Message back.
        return Task.FromResult((TResponse)(object)new Message());
    }

    public Task<bool> TestApi(CancellationToken cancellationToken = default) => Task.FromResult(true);

    public Task DownloadFile(string filePath, Stream destination, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task DownloadFile(TGFile file, Stream destination, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

#pragma warning disable CS0067 // Interface events are not raised by this test fake.
    public event AsyncEventHandler<ApiRequestEventArgs>? OnMakingApiRequest;
    public event AsyncEventHandler<ApiResponseEventArgs>? OnApiResponseReceived;
#pragma warning restore CS0067
}
