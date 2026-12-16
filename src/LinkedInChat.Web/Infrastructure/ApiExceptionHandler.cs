using LinkedInChat.Application.Conversations;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace LinkedInChat.Web.Infrastructure;

/// <summary>
/// Turns known exceptions into ProblemDetails responses. Messages from upstream services are reduced to a status
/// code, so no response body or personal data reaches the browser.
/// </summary>
public sealed partial class ApiExceptionHandler(IProblemDetailsService problems, ILogger<ApiExceptionHandler> log) : IExceptionHandler
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Upstream call failed: {Reason}")]
    private static partial void LogUpstream(ILogger logger, Exception ex, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled error")]
    private static partial void LogUnhandled(ILogger logger, Exception ex);

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        var (status, title, detail) = exception switch
        {
            InvalidRequestException e => (StatusCodes.Status400BadRequest, "Invalid request", e.Message),
            NotFoundException e => (StatusCodes.Status404NotFound, "Not found", e.Message),
            FeatureNotConfiguredException e => (StatusCodes.Status503ServiceUnavailable, "Not configured", e.Message),
            UpstreamServiceException e => (StatusCodes.Status502BadGateway, "Upstream service error",
                $"{e.Message}. Try again later; if it keeps failing, check the service configuration."),
            // Transport errors (DNS, TLS, refused) can name internal hosts: show a generic message, log the detail.
            HttpRequestException => (StatusCodes.Status502BadGateway, "Upstream service error",
                "An external service could not be reached. Try again later."),
            Polly.Timeout.TimeoutRejectedException => (StatusCodes.Status504GatewayTimeout, "Upstream timeout",
                "The external service did not answer in time. If you were sending a message, check the conversation before sending again."),
            Polly.CircuitBreaker.BrokenCircuitException => (StatusCodes.Status503ServiceUnavailable, "Upstream unavailable",
                "The external service is failing repeatedly. Wait a minute and try again."),
            OperationCanceledException when httpContext.RequestAborted.IsCancellationRequested =>
                (499, "Request cancelled", "The request was cancelled."),
            _ => (StatusCodes.Status500InternalServerError, "Unexpected error", "An unexpected error occurred.")
        };

        if (status is StatusCodes.Status502BadGateway or StatusCodes.Status504GatewayTimeout) LogUpstream(log, exception, exception.Message);
        else if (status == StatusCodes.Status500InternalServerError) LogUnhandled(log, exception);

        httpContext.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails { Status = status, Title = title, Detail = detail }
        });
    }
}
