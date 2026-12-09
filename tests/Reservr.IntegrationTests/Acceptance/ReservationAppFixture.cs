using Aspire.Hosting;
using Microsoft.Extensions.Logging;

namespace Reservr.IntegrationTests.Acceptance;

/// <summary>
/// Starts the whole AppHost with its own database for the reservation acceptance tests,
/// with now fixed at 2026-12-05 17:30 Europe/Prague through <c>Clock:FixedNow</c>
/// (spec 0001). Tests use only <see cref="Api"/> (ADR 0003). Requires Docker.
/// </summary>
public sealed class ReservationAppFixture : IAsyncLifetime
{
    public const string FixedNow = "2026-12-05T17:30:00+01:00";

    /// <summary>The now of the second API instance (spec 0008, R5).</summary>
    public const string LaterNow = "2026-12-05T19:30:00+01:00";

    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(3);

    private DistributedApplication? _app;
    private int _nextLaneNumber = 100;

    public HttpClient Api { get; private set; } = null!;

    /// <summary>A second API instance on the same database with now at <see cref="LaterNow"/> (spec 0008, R5).</summary>
    public HttpClient LaterApi { get; private set; } = null!;

    /// <summary>A lane number no other test in this collection uses.</summary>
    public int NextLaneNumber() => Interlocked.Increment(ref _nextLaneNumber);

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

        var api = appHost.CreateResourceBuilder(
                appHost.Resources.OfType<IResourceWithEnvironment>().Single(r => r.Name == "api"))
            .WithEnvironment("Clock__FixedNow", FixedNow);

        // Starts only after the first instance is healthy, so that the two do not apply the migrations at once.
        var database = appHost.Resources.OfType<IResourceWithConnectionString>().Single(r => r.Name == "reservr");
        appHost.AddProject("api-later", ApiProjectPath(), "http")
            .WithReference(appHost.CreateResourceBuilder(database))
            .WaitFor(api)
            .WithHttpHealthCheck("/health")
            .WithEnvironment("Clock__FixedNow", LaterNow);

        _app = await appHost.BuildAsync(cts.Token);
        await _app.StartAsync(cts.Token);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("api", cts.Token);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("api-later", cts.Token);

        // No resilience handler: a retried POST would create a second reservation.
        Api = _app.CreateHttpClient("api");
        LaterApi = _app.CreateHttpClient("api-later");
    }

    private static string ApiProjectPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Reservr.slnx")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory?.FullName ?? throw new InvalidOperationException("Reservr.slnx not found."), "Reservr.Api", "Reservr.Api.csproj");
    }

    public async Task DisposeAsync()
    {
        Api?.Dispose();
        LaterApi?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }
}

/// <summary>Reservation acceptance tests that share one app, database and fixed now.</summary>
[CollectionDefinition(Name)]
public sealed class ReservationAcceptanceCollection : ICollectionFixture<ReservationAppFixture>
{
    public const string Name = "Acceptance, reservations";
}
