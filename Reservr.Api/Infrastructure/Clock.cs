using System.Globalization;
using Microsoft.Extensions.Options;

namespace Reservr.Api.Infrastructure;

/// <summary>
/// Now comes from <see cref="TimeProvider"/>. Outside Production the setting
/// <c>Clock:FixedNow</c> (an ISO 8601 time with an offset) fixes it for the lifetime
/// of the process. Startup is refused when the setting is present in Production or
/// its value is invalid, so a fixed clock never reaches production and a test never
/// runs on the system clock by mistake.
/// </summary>
internal static partial class Clock
{
    public const string FixedNowKey = "Clock:FixedNow";

    // ISO 8601 date and time with a required offset ("+01:00" or "Z").
    private static readonly string[] FixedNowFormats =
    [
        "yyyy-MM-dd'T'HH:mmzzz",
        "yyyy-MM-dd'T'HH:mm:sszzz",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz",
        "yyyy-MM-dd'T'HH:mm'Z'",
        "yyyy-MM-dd'T'HH:mm:ss'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'",
    ];

    public static WebApplicationBuilder AddClock(this WebApplicationBuilder builder)
    {
        var isProduction = builder.Environment.IsProduction();

        // Validated when the host starts: the host logs the failure as an error
        // and stops before the server accepts any request.
        builder.Services.AddOptions<ClockOptions>()
            .Configure(options => options.FixedNow = builder.Configuration[FixedNowKey])
            .Validate(
                options => !(isProduction && options.FixedNow is not null),
                $"{FixedNowKey} must not be set in Production.")
            .Validate(
                options => isProduction || options.FixedNow is null || TryParse(options.FixedNow, out _),
                $"{FixedNowKey} must be an ISO 8601 time with an offset, such as 2026-12-05T17:30:00+01:00.")
            .ValidateOnStart();

        builder.Services.AddSingleton<TimeProvider>(services =>
        {
            var fixedNow = services.GetRequiredService<IOptions<ClockOptions>>().Value.FixedNow;
            return fixedNow is not null && TryParse(fixedNow, out var now)
                ? new FixedTimeProvider(now)
                : TimeProvider.System;
        });

        // Logged when the host starts, once the options are validated: a fixed now is worth noticing.
        builder.Services.AddHostedService<FixedNowWarning>();

        return builder;
    }

    private static bool TryParse(string value, out DateTimeOffset now) =>
        DateTimeOffset.TryParseExact(
            value, FixedNowFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out now);

    private sealed partial class FixedNowWarning(IOptions<ClockOptions> options, ILogger<FixedNowWarning> logger) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            if (options.Value.FixedNow is { } fixedNow)
            {
                LogFixedNow(fixedNow);
            }

            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        [LoggerMessage(Level = LogLevel.Warning, Message = "Clock:FixedNow fixes now at {FixedNow}")]
        private partial void LogFixedNow(string fixedNow);
    }

    private sealed class ClockOptions
    {
        public string? FixedNow { get; set; }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }
}
