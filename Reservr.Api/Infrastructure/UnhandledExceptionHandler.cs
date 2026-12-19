using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Reservr.Api.Infrastructure;

/// <summary>
/// Logs an unhandled exception exactly once, as an error with its use case (spec 0010 R3), and answers
/// <c>500</c> problem details without any detail of the exception. Handling it here also keeps the
/// framework from logging it a second time.
/// </summary>
internal sealed partial class UnhandledExceptionHandler(ILogger<UnhandledExceptionHandler> logger) : IExceptionHandler
{
    public static IServiceCollection AddUnhandledExceptionHandling(IServiceCollection services) =>
        services.AddExceptionHandler<UnhandledExceptionHandler>();

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // A request that fails parameter binding before its handler runs is a bad request, not a failure
        // of a use case: it keeps the framework's 400 and is not logged (spec 0010 R1).
        if (exception is BadHttpRequestException badRequest)
        {
            httpContext.Response.StatusCode = badRequest.StatusCode;
            return true;
        }

        // The exception handler middleware clears the endpoint before it runs the handlers.
        var endpoint = httpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint ?? httpContext.GetEndpoint();
        LogFailed(exception, UseCaseLog.NameOf(endpoint));

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        // Written directly, without content negotiation and without registering the problem details service,
        // which would add a traceId to the refusal bodies of the slices.
        var problem = new ProblemDetails
        {
            Type = "https://tools.ietf.org/html/rfc9110#section-15.6.1",
            Title = "An error occurred while processing your request.",
            Status = StatusCodes.Status500InternalServerError,
        };
        problem.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        await httpContext.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json", cancellationToken);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "{UseCase} failed")]
    private partial void LogFailed(Exception exception, string useCase);
}
