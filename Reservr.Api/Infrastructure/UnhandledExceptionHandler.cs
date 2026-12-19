using Microsoft.AspNetCore.Diagnostics;

namespace Reservr.Api.Infrastructure;

/// <summary>
/// Logs an unhandled exception exactly once, as an error with its use case (spec 0010 R3), and answers
/// <c>500</c> problem details without any detail of the exception. Handling it here also keeps the
/// framework from logging it a second time.
/// </summary>
internal sealed partial class UnhandledExceptionHandler(
    IProblemDetailsService problemDetails, ILogger<UnhandledExceptionHandler> logger) : IExceptionHandler
{
    public static IServiceCollection AddUnhandledExceptionHandling(IServiceCollection services) =>
        services.AddProblemDetails().AddExceptionHandler<UnhandledExceptionHandler>();

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // A request that fails parameter binding before its handler runs is a bad request, not a failure
        // of a use case: it keeps the framework's 400 and is not logged (spec 0010 R1).
        if (exception is BadHttpRequestException badRequest)
        {
            httpContext.Response.StatusCode = badRequest.StatusCode;
            return await problemDetails.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = { Status = badRequest.StatusCode },
            });
        }

        // The exception handler middleware clears the endpoint before it runs the handlers.
        var endpoint = httpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint ?? httpContext.GetEndpoint();
        LogFailed(exception, UseCaseLog.NameOf(endpoint));

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = { Status = StatusCodes.Status500InternalServerError },
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "{UseCase} failed")]
    private partial void LogFailed(Exception exception, string useCase);
}
