using Gcb.Core.Observability;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Gcb.Api.Tests;

/// <summary> Verifies the app serves /health and /metrics, with the Telegram-dependent hosted services removed. </summary>
public sealed class EndpointsTests : IClassFixture<EndpointsTests.Factory>
{
    private readonly Factory _factory;

    public EndpointsTests(Factory factory) => _factory = factory;

    [Fact]
    public async Task Health_endpoint_reports_healthy()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");

        response.EnsureSuccessStatusCode();
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Metrics_endpoint_exposes_the_bot_counters()
    {
        var client = _factory.CreateClient();

        // A counter is rendered once it has a measurement; record one of each so the exporter emits them.
        var metrics = _factory.Services.GetRequiredService<BotMetrics>();
        metrics.UpdateReceived();
        metrics.PollingCycle();
        metrics.PollingError();

        var body = await client.GetStringAsync("/metrics");

        Assert.Contains("gcb_updates_received", body);
        Assert.Contains("gcb_polling_cycles", body);
        Assert.Contains("gcb_polling_errors", body);
    }

    /// <summary> Hosts the app for tests with the Telegram-dependent hosted services removed. </summary>
    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.ConfigureServices(services =>
                services.RemoveAll<IHostedService>());
    }
}
