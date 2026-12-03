using Aspire.Hosting;
using Microsoft.Extensions.Logging;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Starts the whole AppHost (PostgreSQL container + API) with its own database for
/// one acceptance collection. Acceptance tests use only <see cref="Api"/> (ADR 0003).
/// Requires Docker.
/// </summary>
public sealed class AcceptanceAppFixture : IAsyncLifetime
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(3);

    private DistributedApplication? _app;

    public HttpClient Api { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        using var cts = new CancellationTokenSource(StartupTimeout);

        var appHost = await DistributedApplicationTestingBuilder
            .CreateAsync<Projects.Reservr_AppHost>(cts.Token);
        appHost.Services.AddLogging(logging =>
        {
            logging.SetMinimumLevel(LogLevel.Information);
            logging.AddFilter("Aspire.", LogLevel.Warning);
        });

        _app = await appHost.BuildAsync(cts.Token);
        await _app.StartAsync(cts.Token);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("api", cts.Token);

        // No resilience handler: acceptance tests must see each response exactly as
        // the API sent it, and a retried POST would create a second lane.
        Api = _app.CreateHttpClient("api");
    }

    public async Task DisposeAsync()
    {
        Api?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }
}

/// <summary>Acceptance tests that share one app and database. Each observes only the data it created.</summary>
[CollectionDefinition(Name)]
public sealed class AcceptanceCollection : ICollectionFixture<AcceptanceAppFixture>
{
    public const string Name = "Acceptance";
}

/// <summary>Acceptance tests that need a fresh, empty database of their own.</summary>
[CollectionDefinition(Name)]
public sealed class FreshDatabaseAcceptanceCollection : ICollectionFixture<AcceptanceAppFixture>
{
    public const string Name = "Acceptance, fresh database";
}
