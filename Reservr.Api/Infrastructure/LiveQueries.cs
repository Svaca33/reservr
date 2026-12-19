using System.Collections.Concurrent;
using System.Net.ServerSentEvents;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using Npgsql;
using Reservr.Domain;

namespace Reservr.Api.Infrastructure;

/// <summary>
/// The shared mechanism of live queries (ADR 0006): entities record domain events, saving
/// publishes them through PostgreSQL <c>pg_notify</c> in the saving transaction, one
/// listening connection per API instance hands them to the <see cref="DomainEventDispatcher"/>,
/// and <see cref="LiveQueryStreams"/> turns a query into a stream of server-sent events.
/// </summary>
internal static class LiveQueries
{
    /// <summary>The PostgreSQL notification channel domain events are published on.</summary>
    public const string Channel = "domain_events";

    public static WebApplicationBuilder AddLiveQueries(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<DomainEventDispatcher>();
        builder.Services.AddSingleton<LiveQueryStreams>();
        builder.Services.AddHostedService<DomainEventListener>();
        return builder;
    }

    /// <summary>The payload of a notification: the event's type and the entity's id, no data.</summary>
    public static string ToPayload(IDomainEvent domainEvent) => $"{domainEvent.GetType().Name}:{domainEvent.EntityId}";
}

/// <summary>Hands the domain events published by any API instance to the open live queries of this one.</summary>
public sealed class DomainEventDispatcher
{
    private readonly ConcurrentDictionary<Subscription, byte> _subscriptions = new();

    /// <summary>
    /// Calls <paramref name="onChange"/> after every domain event of one of <paramref name="eventTypes"/>,
    /// and after <see cref="Resync"/>, until the result is disposed.
    /// </summary>
    public IDisposable Subscribe(IEnumerable<Type> eventTypes, Action onChange)
    {
        var subscription = new Subscription(eventTypes.Select(t => t.Name).ToHashSet(), onChange, this);
        _subscriptions[subscription] = 0;
        return subscription;
    }

    public void Dispatch(string eventType)
    {
        foreach (var subscription in _subscriptions.Keys.Where(s => s.EventTypes.Contains(eventType)))
        {
            subscription.OnChange();
        }
    }

    /// <summary>Tells every subscriber to query again, because notifications may have been missed.</summary>
    public void Resync()
    {
        foreach (var subscription in _subscriptions.Keys)
        {
            subscription.OnChange();
        }
    }

    private sealed record Subscription(HashSet<string> EventTypes, Action OnChange, DomainEventDispatcher Owner) : IDisposable
    {
        public void Dispose() => Owner._subscriptions.TryRemove(this, out _);
    }
}

/// <summary>The one connection of an API instance that listens for domain events.</summary>
internal sealed partial class DomainEventListener(
    IConfiguration configuration, DomainEventDispatcher dispatcher, ILogger<DomainEventListener> logger) : BackgroundService
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var connectionString = new NpgsqlConnectionStringBuilder(configuration.GetConnectionString("reservr"))
        {
            KeepAlive = 30,
            Pooling = false,
        }.ConnectionString;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync(stoppingToken);
                connection.Notification += (_, e) => Dispatch(e.Payload);
                await using (var listen = new NpgsqlCommand($"LISTEN {LiveQueries.Channel}", connection))
                {
                    await listen.ExecuteNonQueryAsync(stoppingToken);
                }

                // Notifications sent while no connection listened are lost, so every open
                // query asks again each time the connection is (re)established.
                dispatcher.Resync();
                while (true)
                {
                    await connection.WaitAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogConnectionLost(ex);
                await Task.Delay(ReconnectDelay, stoppingToken);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The connection that listens for domain events was lost; reconnecting.")]
    private partial void LogConnectionLost(Exception exception);

    private void Dispatch(string payload)
    {
        var separator = payload.IndexOf(':');
        dispatcher.Dispatch(separator < 0 ? payload : payload[..separator]);
    }
}

/// <summary>Turns a query into a stream of server-sent <c>snapshot</c> events.</summary>
public sealed class LiveQueryStreams(DomainEventDispatcher dispatcher, IOptions<JsonOptions> jsonOptions)
{
    /// <summary>Keeps proxies from closing an idle stream: the snapshot is sent again after this long without a change.</summary>
    private static readonly TimeSpan KeepAlive = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The stream of <paramref name="query"/>: its result at once and again after every domain event
    /// of one of the <paramref name="concerning"/> types that changes it, as JSON.
    /// </summary>
    public async IAsyncEnumerable<SseItem<string>> Snapshots<T>(
        Func<CancellationToken, Task<T>> query,
        IReadOnlyCollection<Type> concerning,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // At most one pending signal: several events while a query runs cost one more query.
        var changed = Channel.CreateBounded<bool>(
            new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

        // Subscribed before the first query, so a change during it is not missed.
        using var subscription = dispatcher.Subscribe(concerning, () => changed.Writer.TryWrite(true));

        string? sent = null;
        while (true)
        {
            var json = JsonSerializer.Serialize(await query(cancellationToken), jsonOptions.Value.SerializerOptions);
            if (json != sent)
            {
                sent = json;
                yield return new SseItem<string>(json, "snapshot");
            }

            using var keepAlive = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            keepAlive.CancelAfter(KeepAlive);
            try
            {
                await changed.Reader.ReadAsync(keepAlive.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                sent = null;
            }
        }
    }
}
