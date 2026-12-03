using Aspire.Hosting;
using Microsoft.Extensions.Logging;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Spec 0001, R9: each example starts its own API instance in the stated environment,
/// with its own (empty) database, and observes only <c>/health</c> and the log (ADR 0003).
/// </summary>
public sealed class ClockStartupTests
{
    private const string ValidFixedNow = "2026-12-05T17:30:00+01:00";

    [Fact]
    public async Task R9_E1()
    {
        await using var api = await StartedApi.StartAsync("Development", ValidFixedNow);

        await api.AssertHealthyAsync();
    }

    [Fact]
    public async Task R9_E2()
    {
        await using var api = await StartedApi.StartAsync("Production", ValidFixedNow);

        await api.AssertStartRefusedAsync();
    }

    [Fact]
    public async Task R9_E3()
    {
        await using var api = await StartedApi.StartAsync("Production", fixedNow: null);

        await api.AssertHealthyAsync();
    }

    [Fact]
    public async Task R9_E4()
    {
        foreach (var invalidFixedNow in new[] { "zítra", "2026-12-05T17:30:00" })
        {
            await using var api = await StartedApi.StartAsync("Development", invalidFixedNow);

            await api.AssertStartRefusedAsync();
        }
    }
}

/// <summary>One AppHost run whose API starts in a chosen environment and with a chosen <c>Clock:FixedNow</c>.</summary>
internal sealed class StartedApi : IAsyncDisposable
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan RefusalWindow = TimeSpan.FromSeconds(30);

    private readonly DistributedApplication _app;

    private StartedApi(DistributedApplication app) => _app = app;

    public static async Task<StartedApi> StartAsync(string environment, string? fixedNow)
    {
        using var cts = new CancellationTokenSource(StartupTimeout);

        var appHost = await DistributedApplicationTestingBuilder
            .CreateAsync<Projects.Reservr_AppHost>(cts.Token);
        appHost.Services.AddLogging(logging =>
        {
            logging.SetMinimumLevel(LogLevel.Information);
            logging.AddFilter("Aspire.", LogLevel.Warning);
        });

        var api = appHost.CreateResourceBuilder(
            appHost.Resources.OfType<IResourceWithEnvironment>().Single(r => r.Name == "api"));
        api.WithEnvironment("ASPNETCORE_ENVIRONMENT", environment);
        if (fixedNow is not null)
        {
            api.WithEnvironment("Clock__FixedNow", fixedNow);
        }

        var app = await appHost.BuildAsync(cts.Token);
        var started = new StartedApi(app);
        await app.StartAsync(cts.Token);
        return started;
    }

    /// <summary>Healthy: <c>GET /health</c> returns 200.</summary>
    public async Task AssertHealthyAsync()
    {
        using var cts = new CancellationTokenSource(StartupTimeout);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("api", cts.Token);

        using var client = _app.CreateHttpClient("api");
        using var response = await client.GetAsync("/health", cts.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>
    /// Start refused: within 30 seconds of the start the log has an error naming
    /// <c>Clock:FixedNow</c>, and <c>GET /health</c> never returns 200 in that time.
    /// </summary>
    public async Task AssertStartRefusedAsync()
    {
        using (var cts = new CancellationTokenSource(StartupTimeout))
        {
            await _app.ResourceNotifications.WaitForResourceAsync(
                "api",
                e => e.Snapshot.State?.Text is { } state
                     && (state == KnownResourceStates.Running
                         || KnownResourceStates.TerminalStates.Contains(state)),
                cts.Token);
        }

        var deadline = DateTime.UtcNow + RefusalWindow;
        using var client = _app.CreateHttpClient("api");
        client.Timeout = TimeSpan.FromSeconds(2);

        while (DateTime.UtcNow < deadline)
        {
            try
            {
                using var response = await client.GetAsync("/health");
                Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
            }
            catch (HttpRequestException)
            {
                // Not listening: not healthy.
            }
            catch (TaskCanceledException)
            {
                // No answer in time: not healthy.
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500));
        }

        var api = _app.Services.GetRequiredService<DistributedApplicationModel>().Resources.Single(r => r.Name == "api");
        var log = new List<LogLine>();
        await foreach (var batch in _app.Services.GetRequiredService<ResourceLoggerService>().GetAllAsync(api))
        {
            log.AddRange(batch);
        }

        // Console log lines carry ANSI colours; "fail" is the console logger's Error level.
        Assert.Contains(log, line => line.Content.Contains("Clock:FixedNow"));
        Assert.Contains(log, line => line.IsErrorMessage || line.Content.Contains("fail"));
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
    }
}
