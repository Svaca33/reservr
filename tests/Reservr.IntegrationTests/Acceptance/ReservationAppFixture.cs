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

    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(3);

    private DistributedApplication? _app;
    private int _nextLaneNumber = 100;

    public HttpClient Api { get; private set; } = null!;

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

        appHost.CreateResourceBuilder(
                appHost.Resources.OfType<IResourceWithEnvironment>().Single(r => r.Name == "api"))
            .WithEnvironment("Clock__FixedNow", FixedNow);

        _app = await appHost.BuildAsync(cts.Token);
        await _app.StartAsync(cts.Token);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("api", cts.Token);

        // No resilience handler: a retried POST would create a second reservation.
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

/// <summary>Reservation acceptance tests that share one app, database and fixed now.</summary>
[CollectionDefinition(Name)]
public sealed class ReservationAcceptanceCollection : ICollectionFixture<ReservationAppFixture>
{
    public const string Name = "Acceptance, reservations";
}
