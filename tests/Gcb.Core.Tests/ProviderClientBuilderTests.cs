using Gcb.Core.Agent;

namespace Gcb.Core.Tests;

/// <summary> The provider client builder resolves each model to its provider's endpoint, key, and headers. </summary>
public sealed class ProviderClientBuilderTests
{
    private static readonly ProviderCredentials Credentials = new()
    {
        GroqApiKey = "groq-key",
        OpenRouterApiKey = "openrouter-key",
    };

    [Fact]
    public void ConfigFor_selects_groq_endpoint_and_key()
    {
        var builder = new ProviderClientBuilder(Credentials);

        var config = builder.ConfigFor(AgentModel.Groq_Gpt_Oss_120b);

        Assert.Equal("https://api.groq.com/openai/v1", config.Endpoint.ToString());
        Assert.Equal("groq-key", config.ApiKey);
        Assert.Empty(config.Headers);
    }

    [Fact]
    public void ConfigFor_selects_openrouter_endpoint_key_and_attribution_headers()
    {
        var builder = new ProviderClientBuilder(Credentials);

        var config = builder.ConfigFor(AgentModel.OpenRouter_DeepSeek_V4_Flash);

        Assert.Equal("https://openrouter.ai/api/v1", config.Endpoint.ToString());
        Assert.Equal("openrouter-key", config.ApiKey);
        Assert.Equal("GroupChatBot", config.Headers["X-Title"]);
        Assert.True(config.Headers.ContainsKey("HTTP-Referer"));
    }
}
