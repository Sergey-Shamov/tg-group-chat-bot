using System.ClientModel;
using System.ClientModel.Primitives;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.AI;
using OpenAI;

namespace Gcb.Core.Agent;

/// <summary> The Groq and OpenRouter API keys a provider client is built against. </summary>
public sealed record ProviderCredentials
{
    /// <summary> The API key for Groq's OpenAI-compatible endpoint. </summary>
    public required string GroqApiKey { get; init; }

    /// <summary> The API key for OpenRouter's OpenAI-compatible endpoint. </summary>
    public required string OpenRouterApiKey { get; init; }
}

/// <summary> The connection settings a chat client is built against for one provider. </summary>
/// <param name="Endpoint"> The provider's OpenAI-compatible base endpoint. </param>
/// <param name="ApiKey"> The API key for the provider. </param>
/// <param name="Headers"> Default headers sent with every request (empty when none). </param>
public sealed record ProviderConfig(Uri Endpoint, string ApiKey, IReadOnlyDictionary<string, string> Headers);

/// <summary>
///     Builds a stateless Responses <see cref="IChatClient"/> for a model against its provider's endpoint and key.
///     Shared plumbing: any agent resolves its client through here, so provider endpoints, keys, and headers live
///     in one place. The client runs stateless (no server-side conversation storage); conversation state is kept
///     by the caller in the agent session.
/// </summary>
public sealed class ProviderClientBuilder(ProviderCredentials credentials)
{
    // OpenRouter's optional attribution headers, surfaced on its usage dashboard.
    // https://openrouter.ai/docs/api-reference/overview#headers
    private static readonly IReadOnlyDictionary<string, string> OpenRouterHeaders = new Dictionary<string, string>
    {
        ["HTTP-Referer"] = "https://github.com/sergey-shamov/group-chat-bot",
        ["X-Title"] = "GroupChatBot",
    };

    private static readonly IReadOnlyDictionary<string, string> NoHeaders = new Dictionary<string, string>();

    /// <summary> Resolves the endpoint, key, and headers for the model's provider. </summary>
    public ProviderConfig ConfigFor(AgentModel model) => model.ToProvider() switch
    {
        Provider.Groq => new ProviderConfig(
            new Uri("https://api.groq.com/openai/v1"),
            credentials.GroqApiKey,
            NoHeaders),
        Provider.OpenRouter => new ProviderConfig(
            new Uri("https://openrouter.ai/api/v1"),
            credentials.OpenRouterApiKey,
            OpenRouterHeaders),
        var provider => throw new ArgumentOutOfRangeException(nameof(model), provider, "Unknown provider."),
    };

    /// <summary> Builds the stateless Responses chat client for the model against its provider. </summary>
    [ExcludeFromCodeCoverage] // Thin SDK construction; the provider selection it depends on is covered via ConfigFor.
    public IChatClient BuildResponsesClient(AgentModel model)
    {
        var config = ConfigFor(model);
        var clientOptions = new OpenAIClientOptions { Endpoint = config.Endpoint };
        if (config.Headers.Count > 0)
            clientOptions.AddPolicy(new DefaultHeadersPolicy(config.Headers), PipelinePosition.PerCall);

        var openAiClient = new OpenAIClient(new ApiKeyCredential(config.ApiKey), clientOptions);
#pragma warning disable OPENAI001 // The Responses API is experimental in the OpenAI SDK.
        return openAiClient.GetResponsesClient().AsIChatClient(model.ToModelId());
#pragma warning restore OPENAI001
    }

    /// <summary> Sets a fixed set of default headers on every request (e.g. a provider's attribution headers). </summary>
    [ExcludeFromCodeCoverage]
    private sealed class DefaultHeadersPolicy(IReadOnlyDictionary<string, string> headers) : PipelinePolicy
    {
        public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int index)
        {
            Apply(message);
            ProcessNext(message, pipeline, index);
        }

        public override async ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int index)
        {
            Apply(message);
            await ProcessNextAsync(message, pipeline, index);
        }

        private void Apply(PipelineMessage message)
        {
            foreach (var (name, value) in headers)
                message.Request.Headers.Set(name, value);
        }
    }
}
