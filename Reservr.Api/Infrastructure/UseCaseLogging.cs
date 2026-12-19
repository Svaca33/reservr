namespace Reservr.Api.Infrastructure;

/// <summary>
/// Logs the start and the outcome of every use case (spec 0010 R1, R2). The endpoint mapping adds it
/// to every feature endpoint, so a slice never logs its own start or end. A slice adds its own
/// non-personal properties to the entries with <see cref="UseCaseLog.AddProperty"/>.
/// </summary>
internal sealed partial class UseCaseLoggingFilter(ILogger<UseCaseLoggingFilter> logger) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;
        var useCase = UseCaseLog.NameOf(httpContext.GetEndpoint());
        var properties = new Dictionary<string, object?> { ["UseCase"] = useCase };
        foreach (var (key, value) in httpContext.Request.RouteValues)
        {
            properties[key] = value;
        }

        httpContext.Items[UseCaseLog.PropertiesKey] = properties;

        using (logger.BeginScope(properties))
        {
            LogStarted(useCase);
            var result = await next(context);

            // The stream of a live query or the body of a response is written only when the result
            // executes, so the outcome is logged once that is done.
            return new LoggedResult(result as IResult, result, useCase, properties, logger, this);
        }
    }

    private sealed class LoggedResult(
        IResult? inner, object? raw, string useCase, Dictionary<string, object?> properties,
        ILogger logger, UseCaseLoggingFilter owner) : IResult
    {
        public async Task ExecuteAsync(HttpContext httpContext)
        {
            try
            {
                if (inner is not null)
                {
                    await inner.ExecuteAsync(httpContext);
                }
                else if (raw is not null)
                {
                    await httpContext.Response.WriteAsJsonAsync(raw, raw.GetType(), httpContext.RequestAborted);
                }
            }
            catch (OperationCanceledException) when (httpContext.RequestAborted.IsCancellationRequested)
            {
                // A client that disconnects ends a stream: a success, not an error.
            }

            var status = httpContext.Response.StatusCode;
            if (status == StatusCodes.Status201Created
                && httpContext.Response.Headers.Location.ToString() is { Length: > 0 } location)
            {
                properties["Location"] = location;
            }

            using (logger.BeginScope(properties))
            {
                if (status < StatusCodes.Status400BadRequest)
                {
                    owner.LogSucceeded(useCase, status);
                }
                else
                {
                    owner.LogRefused(useCase, status);
                }
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{UseCase} started")]
    private partial void LogStarted(string useCase);

    [LoggerMessage(Level = LogLevel.Information, Message = "{UseCase} succeeded with {StatusCode}")]
    private partial void LogSucceeded(string useCase, int statusCode);

    [LoggerMessage(Level = LogLevel.Information, Message = "{UseCase} refused with {StatusCode}")]
    private partial void LogRefused(string useCase, int statusCode);
}

/// <summary>What a slice may do about logging: add non-personal properties to the entries of its use case.</summary>
public static class UseCaseLog
{
    internal const string PropertiesKey = "Reservr.UseCaseLogProperties";

    /// <summary>
    /// Adds a property to the outcome entry of the running use case (a logging scope). Never pass
    /// personal data or a staff member's free text (spec 0010 R4).
    /// </summary>
    public static void AddProperty(this HttpContext httpContext, string name, object? value)
    {
        if (httpContext.Items[PropertiesKey] is Dictionary<string, object?> properties)
        {
            properties[name] = value;
        }
    }

    /// <summary>The use case's name: the name of its endpoint.</summary>
    internal static string NameOf(Endpoint? endpoint) =>
        endpoint?.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName ?? endpoint?.DisplayName ?? "Unknown";
}
